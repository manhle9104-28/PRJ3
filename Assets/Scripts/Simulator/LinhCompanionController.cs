using PRJ3.Player;
using PRJ3.Scooter;
using UnityEngine;

namespace PRJ3.Simulator
{
    /// <summary>
    /// Procedural minimalist 3D companion NPC for Linh.
    /// Moves and animates smoothly across daily stages: cooking morning sausage at HomeKitchenPoint,
    /// waiting at HomeDoorPoint, riding pillion behind the player on the scooter, waiting at DinhThonWaitPoint,
    /// riding home through evening rush hour, and cooking/eating dinner at home.
    /// Runs at execution order 60 so pillion seat alignment happens right after NetworkPlayerController (50).
    /// </summary>
    [DefaultExecutionOrder(60)]
    public class LinhCompanionController : MonoBehaviour
    {
        public static LinhCompanionController Instance { get; private set; }

        [Header("Daily Anchor Points")]
        public Transform HomeKitchenPoint;
        public Transform HomeDiningPoint;
        public Transform HomeDoorPoint;
        public Transform DinhThonWaitPoint;

        [Header("Pillion Seat Offset (Relative to Scooter SeatPoint)")]
        [SerializeField] private Vector3 pillionLocalOffset = new Vector3(0f, 0.04f, -0.34f);
        [SerializeField] private float seatedVisualYOffset = -0.60f;
        [SerializeField] private float homeArrivalRadius = 18f;

        public bool IsRidingPillion { get; private set; }

        private enum LinhPoseMode
        {
            Cooking,
            WaitingIdle,
            RidingPillion,
            DiningRelax
        }

        private Transform _visualRoot;
        private Transform _headPivot;
        private Transform _leftArmPivot;
        private Transform _rightArmPivot;
        private Transform _legsPivot;
        private GameObject _helmetRoot;
        private GameObject _spatulaVisual;

        private LinhPoseMode _poseMode = LinhPoseMode.Cooking;
        private Vector3 _visualBaseLocalPos;
        private float _animTime;
        private bool _wasRidingPillion;

        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");
        private static readonly int SmoothnessProp = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicProp = Shader.PropertyToID("_Metallic");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            EnsureVisualsBuilt();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Configures all 4 world anchor transforms cleanly from a scene builder or runtime script.
        /// </summary>
        public void ConfigureAnchors(Transform kitchen, Transform dining, Transform door, Transform dinhThon)
        {
            HomeKitchenPoint = kitchen;
            HomeDiningPoint = dining;
            HomeDoorPoint = door;
            DinhThonWaitPoint = dinhThon;
        }

        private void LateUpdate()
        {
            EnsureVisualsBuilt();
            _animTime += Time.deltaTime;

            GoldmoonGameState state = GoldmoonGameState.Instance;
            NetworkPlayerController localPlayer = NetworkPlayerController.LocalInstance;

            if (state == null || state.Today == null)
            {
                PlaceAtAnchorOrFallback(HomeKitchenPoint, StationType.KitchenStove, new Vector3(0.65f, 0f, 0f));
                _poseMode = LinhPoseMode.Cooking;
                IsRidingPillion = false;
                UpdateVisualAnimation(null);
                return;
            }

            DailyChecklist today = state.Today;
            bool playerRidingScooter =
                localPlayer != null &&
                localPlayer.IsRiding &&
                localPlayer.ActiveScooter != null &&
                localPlayer.ActiveScooter.Rig != null &&
                localPlayer.ActiveScooter.Rig.SeatPoint != null;

            bool morningPreppedNotDropped =
                today.AteMorningSausage &&
                today.BrushedAndWashed &&
                !today.DroppedLinhAtDinhThon;

            bool eveningInHomeRoutine =
                today.CookedDinner ||
                today.Showered ||
                today.AteDinner ||
                today.WashedDishes ||
                state.CurrentStage == DayStage.EveningHomeRoutine ||
                state.CurrentStage == DayStage.ReadyToSleep;

            bool eveningPickedUpStillCommuting =
                today.PickedUpLinh &&
                !eveningInHomeRoutine &&
                (state.IsLinhRidingWithPlayer || playerRidingScooter);

            // Check if player returned near home after picking Linh up in the evening and dismounted
            if (eveningPickedUpStillCommuting && !playerRidingScooter && localPlayer != null && IsNearHome(localPlayer.transform.position))
            {
                eveningPickedUpStillCommuting = false;
                eveningInHomeRoutine = true;
            }

            bool shouldRideOnScooter =
                playerRidingScooter &&
                (state.IsLinhRidingWithPlayer || morningPreppedNotDropped || eveningPickedUpStillCommuting) &&
                !eveningInHomeRoutine;

            if (shouldRideOnScooter)
            {
                AlignPillionOnScooter(localPlayer.ActiveScooter);
                IsRidingPillion = true;
                _poseMode = LinhPoseMode.RidingPillion;
            }
            else
            {
                IsRidingPillion = false;

                if (!today.AteMorningSausage || !today.BrushedAndWashed)
                {
                    // Morning before prep: cooking morning sausage at kitchen
                    PlaceAtAnchorOrFallback(HomeKitchenPoint, StationType.KitchenStove, new Vector3(0.55f, 0f, -0.35f));
                    _poseMode = LinhPoseMode.Cooking;
                }
                else if (!today.DroppedLinhAtDinhThon)
                {
                    // Ready to commute: waiting by home door (or right beside player's parked scooter if dismounted en route)
                    PlaceAtAnchorOrFallback(HomeDoorPoint, StationType.KitchenStove, new Vector3(0f, 0f, 2.5f));
                    FaceNearbyPlayer(localPlayer, 10f);
                    _poseMode = LinhPoseMode.WaitingIdle;
                }
                else if (!today.PickedUpLinh)
                {
                    // Dropped off at Dinh Thon until evening pickup
                    PlaceAtAnchorOrFallback(DinhThonWaitPoint, StationType.DinhThonStop, new Vector3(0.9f, 0f, 0f));
                    FaceNearbyPlayer(localPlayer, 14f);
                    _poseMode = LinhPoseMode.WaitingIdle;
                }
                else if (eveningPickedUpStillCommuting && localPlayer != null && !IsNearHome(localPlayer.transform.position))
                {
                    // Dismounted mid-commute before reaching home: wait politely beside player
                    Vector3 waitPos = localPlayer.transform.position + localPlayer.transform.right * 1.15f;
                    waitPos.y = localPlayer.transform.position.y;
                    transform.position = Vector3.Lerp(transform.position, waitPos, 1f - Mathf.Exp(-10f * Time.deltaTime));
                    FaceNearbyPlayer(localPlayer, 16f);
                    _poseMode = LinhPoseMode.WaitingIdle;
                }
                else if (!today.CookedDinner)
                {
                    // Back home in evening: preparing dinner together
                    PlaceAtAnchorOrFallback(HomeKitchenPoint, StationType.KitchenStove, new Vector3(0.55f, 0f, -0.35f));
                    _poseMode = LinhPoseMode.Cooking;
                }
                else
                {
                    // Dinner & relaxing at dining table
                    PlaceAtAnchorOrFallback(HomeDiningPoint, StationType.DiningTable, new Vector3(0.8f, 0f, 0f));
                    FaceNearbyPlayer(localPlayer, 8f);
                    _poseMode = LinhPoseMode.DiningRelax;
                }
            }

            UpdateVisualAnimation(localPlayer);
            _wasRidingPillion = IsRidingPillion;
        }

        private void AlignPillionOnScooter(NetworkScooter scooter)
        {
            Transform seat = scooter.Rig.SeatPoint;
            Vector3 targetWorldPos = seat.TransformPoint(pillionLocalOffset);
            Quaternion targetWorldRot = seat.rotation;

            if (!_wasRidingPillion)
            {
                transform.SetPositionAndRotation(targetWorldPos, targetWorldRot);
            }
            else
            {
                // Snap cleanly in LateUpdate right after scooter body lean updates to guarantee zero lag
                transform.SetPositionAndRotation(targetWorldPos, targetWorldRot);
            }
        }

        private void PlaceAtAnchorOrFallback(Transform anchor, StationType fallbackStation, Vector3 fallbackOffset)
        {
            Vector3 targetPos;
            Quaternion targetRot;

            if (anchor != null)
            {
                targetPos = anchor.position;
                targetRot = anchor.rotation;
            }
            else
            {
                InteractableStation station = InteractableStation.FindByType(fallbackStation);
                if (station != null)
                {
                    targetPos = station.InteractionPosition + fallbackOffset;
                    targetRot = station.transform.rotation;
                }
                else
                {
                    return;
                }
            }

            if (_wasRidingPillion || (transform.position - targetPos).sqrMagnitude > 25f)
            {
                transform.SetPositionAndRotation(targetPos, targetRot);
            }
            else
            {
                float smooth = 1f - Mathf.Exp(-8f * Time.deltaTime);
                transform.position = Vector3.Lerp(transform.position, targetPos, smooth);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, smooth);
            }
        }

        private void FaceNearbyPlayer(NetworkPlayerController localPlayer, float maxDistance)
        {
            if (localPlayer == null)
            {
                return;
            }

            Vector3 toPlayer = localPlayer.transform.position - transform.position;
            toPlayer.y = 0f;
            float distSq = toPlayer.sqrMagnitude;
            if (distSq > 0.04f && distSq <= maxDistance * maxDistance)
            {
                Quaternion lookRot = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, 1f - Mathf.Exp(-6f * Time.deltaTime));
            }
        }

        private bool IsNearHome(Vector3 worldPos)
        {
            Vector3 homeRef;
            if (HomeDoorPoint != null)
            {
                homeRef = HomeDoorPoint.position;
            }
            else if (HomeKitchenPoint != null)
            {
                homeRef = HomeKitchenPoint.position;
            }
            else
            {
                InteractableStation kitchen = InteractableStation.FindByType(StationType.KitchenStove);
                if (kitchen == null)
                {
                    return false;
                }
                homeRef = kitchen.InteractionPosition;
            }

            Vector3 delta = worldPos - homeRef;
            delta.y = 0f;
            return delta.sqrMagnitude <= homeArrivalRadius * homeArrivalRadius;
        }

        private void UpdateVisualAnimation(NetworkPlayerController localPlayer)
        {
            if (_visualRoot == null)
            {
                return;
            }

            if (_helmetRoot != null)
            {
                _helmetRoot.SetActive(_poseMode == LinhPoseMode.RidingPillion);
            }

            if (_spatulaVisual != null)
            {
                _spatulaVisual.SetActive(_poseMode == LinhPoseMode.Cooking);
            }

            float breathe = Mathf.Sin(_animTime * 2.3f) * 0.014f;

            if (_poseMode == LinhPoseMode.RidingPillion)
            {
                _visualRoot.localPosition = new Vector3(0f, seatedVisualYOffset + breathe * 0.4f, 0f);
                _visualRoot.localRotation = Quaternion.Euler(7f, 0f, 0f);

                if (_legsPivot != null)
                {
                    _legsPivot.localRotation = Quaternion.Euler(-48f, 0f, 0f);
                }

                // Hands reaching gently forward toward the rider's waist
                if (_leftArmPivot != null)
                {
                    _leftArmPivot.localRotation = Quaternion.Euler(-46f, 14f, 8f);
                }

                if (_rightArmPivot != null)
                {
                    _rightArmPivot.localRotation = Quaternion.Euler(-46f, -14f, -8f);
                }

                if (_headPivot != null)
                {
                    float glance = Mathf.Sin(_animTime * 0.9f) * 8f;
                    _headPivot.localRotation = Quaternion.Euler(-4f, glance, 0f);
                }
            }
            else if (_poseMode == LinhPoseMode.Cooking)
            {
                _visualRoot.localPosition = _visualBaseLocalPos + new Vector3(0f, breathe, 0f);
                _visualRoot.localRotation = Quaternion.Euler(0f, Mathf.Sin(_animTime * 1.1f) * 3f, 0f);

                if (_legsPivot != null)
                {
                    _legsPivot.localRotation = Quaternion.identity;
                }

                // Right hand gently stirring morning sausage / evening dinner
                if (_leftArmPivot != null)
                {
                    _leftArmPivot.localRotation = Quaternion.Euler(-22f, 8f, 10f);
                }

                if (_rightArmPivot != null)
                {
                    float stir = Mathf.Sin(_animTime * 5.2f) * 14f;
                    _rightArmPivot.localRotation = Quaternion.Euler(-44f + stir * 0.5f, -12f + stir, -8f);
                }

                if (_headPivot != null)
                {
                    _headPivot.localRotation = Quaternion.Euler(10f, Mathf.Sin(_animTime * 1.4f) * 6f, 0f);
                }
            }
            else
            {
                _visualRoot.localPosition = _visualBaseLocalPos + new Vector3(0f, breathe, 0f);
                _visualRoot.localRotation = Quaternion.identity;

                if (_legsPivot != null)
                {
                    _legsPivot.localRotation = Quaternion.identity;
                }

                bool waveAtPlayer = false;
                if (_poseMode == LinhPoseMode.WaitingIdle && localPlayer != null)
                {
                    float dist = Vector3.Distance(localPlayer.transform.position, transform.position);
                    waveAtPlayer = dist >= 2.2f && dist <= 13f;
                }

                if (_leftArmPivot != null)
                {
                    _leftArmPivot.localRotation = Quaternion.Euler(Mathf.Sin(_animTime * 1.6f) * 3f, 0f, 8f);
                }

                if (_rightArmPivot != null)
                {
                    if (waveAtPlayer)
                    {
                        float wave = Mathf.Sin(_animTime * 7.5f) * 18f;
                        _rightArmPivot.localRotation = Quaternion.Euler(-138f, 0f, -18f + wave);
                    }
                    else
                    {
                        _rightArmPivot.localRotation = Quaternion.Euler(-Mathf.Sin(_animTime * 1.6f) * 3f, 0f, -8f);
                    }
                }

                if (_headPivot != null)
                {
                    float sway = Mathf.Sin(_animTime * 1.3f) * 5f;
                    _headPivot.localRotation = Quaternion.Euler(0f, sway, Mathf.Sin(_animTime * 0.9f) * 2f);
                }
            }
        }

        private void EnsureVisualsBuilt()
        {
            if (_visualRoot != null)
            {
                return;
            }

            Transform existing = transform.Find("LinhVisualRoot");
            if (existing != null)
            {
                _visualRoot = existing;
                _headPivot = existing.Find("HeadPivot");
                _leftArmPivot = existing.Find("LeftArmPivot");
                _rightArmPivot = existing.Find("RightArmPivot");
                _legsPivot = existing.Find("LegsPivot");
                Transform helmet = _headPivot != null ? _headPivot.Find("PillionHelmet") : null;
                _helmetRoot = helmet != null ? helmet.gameObject : null;
                Transform spatula = _rightArmPivot != null ? _rightArmPivot.Find("CookingSpatula") : null;
                _spatulaVisual = spatula != null ? spatula.gameObject : null;
                _visualBaseLocalPos = Vector3.zero;
                return;
            }

            GameObject rootObj = new GameObject("LinhVisualRoot");
            rootObj.transform.SetParent(transform, false);
            _visualRoot = rootObj.transform;
            _visualBaseLocalPos = Vector3.zero;

            // Warm pastel URP Lit palette — zero pink shaders
            Material skinMat = CreateLitMaterial("LinhSkin", new Color(0.96f, 0.82f, 0.72f, 1f), 0.18f, 0f);
            Material hairMat = CreateLitMaterial("LinhHair", new Color(0.16f, 0.11f, 0.09f, 1f), 0.35f, 0f);
            Material dressMat = CreateLitMaterial("LinhPastelDress", new Color(0.93f, 0.68f, 0.70f, 1f), 0.20f, 0f);
            Material cardiganMat = CreateLitMaterial("LinhCreamCardigan", new Color(0.97f, 0.93f, 0.87f, 1f), 0.22f, 0f);
            Material shoeMat = CreateLitMaterial("LinhSneakers", new Color(0.95f, 0.95f, 0.94f, 1f), 0.30f, 0f);
            Material eyeMat = CreateLitMaterial("LinhEyes", new Color(0.08f, 0.07f, 0.08f, 1f), 0.85f, 0.1f);
            Material helmetMat = CreateLitMaterial("LinhHelmet", new Color(0.74f, 0.90f, 0.84f, 1f), 0.62f, 0.05f);
            Material visorMat = CreateLitMaterial("LinhHelmetVisor", new Color(0.12f, 0.15f, 0.19f, 1f), 0.88f, 0.15f);
            Material spatulaMat = CreateLitMaterial("LinhSpatula", new Color(0.76f, 0.78f, 0.82f, 1f), 0.65f, 0.7f);

            // Legs pivot (at hip height so sitting bends cleanly)
            _legsPivot = CreateEmpty("LegsPivot", _visualRoot, new Vector3(0f, 0.62f, 0f));
            CreatePart("LeftLeg", PrimitiveType.Capsule, _legsPivot, new Vector3(-0.085f, -0.30f, 0f), Quaternion.identity, new Vector3(0.115f, 0.30f, 0.115f), skinMat);
            CreatePart("RightLeg", PrimitiveType.Capsule, _legsPivot, new Vector3(0.085f, -0.30f, 0f), Quaternion.identity, new Vector3(0.115f, 0.30f, 0.115f), skinMat);
            CreatePart("LeftShoe", PrimitiveType.Cube, _legsPivot, new Vector3(-0.085f, -0.58f, 0.04f), Quaternion.identity, new Vector3(0.11f, 0.075f, 0.20f), shoeMat);
            CreatePart("RightShoe", PrimitiveType.Cube, _legsPivot, new Vector3(0.085f, -0.58f, 0.04f), Quaternion.identity, new Vector3(0.11f, 0.075f, 0.20f), shoeMat);

            // Flowing pastel A-line skirt & torso cardigan
            CreatePart("DressSkirt", PrimitiveType.Cylinder, _visualRoot, new Vector3(0f, 0.66f, 0f), Quaternion.identity, new Vector3(0.38f, 0.23f, 0.34f), dressMat);
            CreatePart("DressWaist", PrimitiveType.Capsule, _visualRoot, new Vector3(0f, 0.92f, 0f), Quaternion.identity, new Vector3(0.32f, 0.24f, 0.25f), dressMat);
            CreatePart("CardiganLeft", PrimitiveType.Capsule, _visualRoot, new Vector3(-0.105f, 1.04f, -0.01f), Quaternion.identity, new Vector3(0.20f, 0.22f, 0.26f), cardiganMat);
            CreatePart("CardiganRight", PrimitiveType.Capsule, _visualRoot, new Vector3(0.105f, 1.04f, -0.01f), Quaternion.identity, new Vector3(0.20f, 0.22f, 0.26f), cardiganMat);
            CreatePart("CardiganBack", PrimitiveType.Cube, _visualRoot, new Vector3(0f, 1.04f, -0.085f), Quaternion.identity, new Vector3(0.33f, 0.32f, 0.10f), cardiganMat);
            CreatePart("Neck", PrimitiveType.Cylinder, _visualRoot, new Vector3(0f, 1.24f, 0f), Quaternion.identity, new Vector3(0.10f, 0.07f, 0.10f), skinMat);

            // Arms
            _leftArmPivot = CreateEmpty("LeftArmPivot", _visualRoot, new Vector3(-0.22f, 1.16f, 0f));
            CreatePart("LeftSleeve", PrimitiveType.Capsule, _leftArmPivot, new Vector3(0f, -0.17f, 0f), Quaternion.identity, new Vector3(0.105f, 0.19f, 0.105f), cardiganMat);
            CreatePart("LeftHand", PrimitiveType.Sphere, _leftArmPivot, new Vector3(0f, -0.36f, 0.01f), Quaternion.identity, new Vector3(0.085f, 0.085f, 0.085f), skinMat);

            _rightArmPivot = CreateEmpty("RightArmPivot", _visualRoot, new Vector3(0.22f, 1.16f, 0f));
            CreatePart("RightSleeve", PrimitiveType.Capsule, _rightArmPivot, new Vector3(0f, -0.17f, 0f), Quaternion.identity, new Vector3(0.105f, 0.19f, 0.105f), cardiganMat);
            CreatePart("RightHand", PrimitiveType.Sphere, _rightArmPivot, new Vector3(0f, -0.36f, 0.01f), Quaternion.identity, new Vector3(0.085f, 0.085f, 0.085f), skinMat);

            // Tiny spatula visible while cooking morning sausage / dinner
            Transform spatulaPivot = CreateEmpty("CookingSpatula", _rightArmPivot, new Vector3(0f, -0.36f, 0.12f));
            CreatePart("SpatulaHandle", PrimitiveType.Cylinder, spatulaPivot, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.018f, 0.13f, 0.018f), spatulaMat);
            CreatePart("SpatulaBlade", PrimitiveType.Cube, spatulaPivot, new Vector3(0f, 0f, 0.15f), Quaternion.identity, new Vector3(0.07f, 0.01f, 0.09f), spatulaMat);
            _spatulaVisual = spatulaPivot.gameObject;

            // Head, face & styled chestnut hair
            _headPivot = CreateEmpty("HeadPivot", _visualRoot, new Vector3(0f, 1.38f, 0f));
            CreatePart("HeadSphere", PrimitiveType.Sphere, _headPivot, Vector3.zero, Quaternion.identity, new Vector3(0.25f, 0.27f, 0.26f), skinMat);
            CreatePart("LeftEye", PrimitiveType.Sphere, _headPivot, new Vector3(-0.052f, 0.015f, 0.115f), Quaternion.identity, new Vector3(0.028f, 0.032f, 0.02f), eyeMat);
            CreatePart("RightEye", PrimitiveType.Sphere, _headPivot, new Vector3(0.052f, 0.015f, 0.115f), Quaternion.identity, new Vector3(0.028f, 0.032f, 0.02f), eyeMat);

            // Stylized bob + shoulder-length back hair
            CreatePart("HairCrown", PrimitiveType.Sphere, _headPivot, new Vector3(0f, 0.035f, -0.02f), Quaternion.identity, new Vector3(0.275f, 0.26f, 0.28f), hairMat);
            CreatePart("HairBackDrape", PrimitiveType.Capsule, _headPivot, new Vector3(0f, -0.10f, -0.095f), Quaternion.Euler(10f, 0f, 0f), new Vector3(0.25f, 0.20f, 0.15f), hairMat);
            CreatePart("HairSideLeft", PrimitiveType.Capsule, _headPivot, new Vector3(-0.115f, -0.04f, 0.02f), Quaternion.Euler(0f, 0f, 8f), new Vector3(0.085f, 0.13f, 0.10f), hairMat);
            CreatePart("HairSideRight", PrimitiveType.Capsule, _headPivot, new Vector3(0.115f, -0.04f, 0.02f), Quaternion.Euler(0f, 0f, -8f), new Vector3(0.085f, 0.13f, 0.10f), hairMat);
            CreatePart("HairPonytailBun", PrimitiveType.Sphere, _headPivot, new Vector3(0f, 0.05f, -0.16f), Quaternion.identity, new Vector3(0.11f, 0.11f, 0.11f), hairMat);

            // Pastel mint open-face scooter helmet (shown automatically while riding pillion)
            Transform helmetPivot = CreateEmpty("PillionHelmet", _headPivot, new Vector3(0f, 0.03f, 0f));
            CreatePart("HelmetShell", PrimitiveType.Sphere, helmetPivot, Vector3.zero, Quaternion.identity, new Vector3(0.31f, 0.30f, 0.32f), helmetMat);
            CreatePart("HelmetVisor", PrimitiveType.Cube, helmetPivot, new Vector3(0f, 0.01f, 0.135f), Quaternion.identity, new Vector3(0.22f, 0.085f, 0.09f), visorMat);
            _helmetRoot = helmetPivot.gameObject;
            _helmetRoot.SetActive(false);
        }

        private static Transform CreateEmpty(string name, Transform parent, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            Transform tr = go.transform;
            tr.SetParent(parent, false);
            tr.localPosition = localPos;
            tr.localRotation = Quaternion.identity;
            tr.localScale = Vector3.one;
            return tr;
        }

        private static void CreatePart(
            string name,
            PrimitiveType primitiveType,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(primitiveType);
            go.name = name;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(col);
                }
                else
                {
                    DestroyImmediate(col);
                }
            }

            Transform tr = go.transform;
            tr.SetParent(parent, false);
            tr.localPosition = localPos;
            tr.localRotation = localRot;
            tr.localScale = localScale;

            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null && mat != null)
            {
                renderer.sharedMaterial = mat;
            }
        }

        private static Material CreateLitMaterial(string name, Color color, float smoothness, float metallic)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader) { name = name };
            if (mat.HasProperty(BaseColorProp))
            {
                mat.SetColor(BaseColorProp, color);
            }
            if (mat.HasProperty(ColorProp))
            {
                mat.SetColor(ColorProp, color);
            }
            if (mat.HasProperty(SmoothnessProp))
            {
                mat.SetFloat(SmoothnessProp, smoothness);
            }
            if (mat.HasProperty(MetallicProp))
            {
                mat.SetFloat(MetallicProp, metallic);
            }
            return mat;
        }
    }
}
