using PRJ3.Player;
using PRJ3.Scooter;
using UnityEngine;

namespace PRJ3.Simulator
{
    /// <summary>
    /// Stylized 3D companion NPC for Linh built with <see cref="StylizedCharacterBuilder"/>.
    /// Moves and animates smoothly across daily stages: cooking morning sausage at HomeKitchenPoint,
    /// waiting at HomeDoorPoint, riding pillion behind the player on the scooter (wearing her pastel mint half-helmet),
    /// waiting at DinhThonWaitPoint, riding home through evening rush hour, and cooking/eating dinner at home.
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
        [SerializeField] private float seatedVisualYOffset = -0.44f;
        [SerializeField] private float homeArrivalRadius = 18f;

        public bool IsRidingPillion { get; private set; }
        public StylizedCharacterRig CharacterRig => _characterRig;

        private enum LinhPoseMode
        {
            Cooking,
            WaitingIdle,
            RidingPillion,
            DiningRelax
        }

        private Transform _visualRoot;
        private StylizedCharacterRig _characterRig;

        private LinhPoseMode _poseMode = LinhPoseMode.Cooking;
        private Vector3 _visualBaseLocalPos;
        private float _animTime;
        private bool _wasRidingPillion;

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
            if (_visualRoot == null || _characterRig == null)
            {
                return;
            }

            if (_characterRig.HelmetObject != null)
            {
                _characterRig.HelmetObject.SetActive(_poseMode == LinhPoseMode.RidingPillion);
            }

            if (_characterRig.PropObject != null)
            {
                _characterRig.PropObject.SetActive(_poseMode == LinhPoseMode.Cooking);
            }

            if (_poseMode == LinhPoseMode.RidingPillion)
            {
                // Clamp legacy serialized offset (-0.60) smoothly so seated hips rest cleanly on the pillion cushion
                float pillionY = Mathf.Approximately(seatedVisualYOffset, -0.60f) ? -0.44f : seatedVisualYOffset;
                _visualRoot.localPosition = new Vector3(0f, pillionY, 0f);
                _visualRoot.localRotation = Quaternion.identity;

                _characterRig.SetScooterRiderPose(isPassenger: true, steerNormalized: 0f, time: _animTime);
            }
            else if (_poseMode == LinhPoseMode.Cooking)
            {
                _visualRoot.localPosition = _visualBaseLocalPos;
                _visualRoot.localRotation = Quaternion.Euler(0f, Mathf.Sin(_animTime * 1.1f) * 3f, 0f);

                if (_characterRig.IsSeated)
                {
                    _characterRig.SetSeatedPose(false);
                }

                _characterRig.SetIdleBreathing(_animTime);

                // Left hand steadying near stove, right hand gently stirring morning sausage / evening dinner with spatula
                if (_characterRig.LeftArm != null)
                {
                    _characterRig.LeftArm.localRotation = Quaternion.Euler(-22f, 10f, 9f);
                }
                if (_characterRig.LeftForearm != null)
                {
                    _characterRig.LeftForearm.localRotation = Quaternion.Euler(-34f, 12f, 0f);
                }

                float stir = Mathf.Sin(_animTime * 5.2f) * 12f;
                if (_characterRig.RightArm != null)
                {
                    _characterRig.RightArm.localRotation = Quaternion.Euler(-40f + stir * 0.45f, -10f + stir * 0.7f, -8f);
                }
                if (_characterRig.RightForearm != null)
                {
                    _characterRig.RightForearm.localRotation = Quaternion.Euler(-44f + stir * 0.35f, -10f, 0f);
                }

                if (_characterRig.Head != null)
                {
                    _characterRig.Head.localRotation = Quaternion.Euler(11f, Mathf.Sin(_animTime * 1.4f) * 6f, 0f);
                }
            }
            else
            {
                _visualRoot.localPosition = _visualBaseLocalPos;
                _visualRoot.localRotation = Quaternion.identity;

                if (_characterRig.IsSeated)
                {
                    _characterRig.SetSeatedPose(false);
                }

                _characterRig.SetIdleBreathing(_animTime);

                bool waveAtPlayer = false;
                if (_poseMode == LinhPoseMode.WaitingIdle && localPlayer != null)
                {
                    float dist = Vector3.Distance(localPlayer.transform.position, transform.position);
                    waveAtPlayer = dist >= 2.2f && dist <= 13f;
                }

                if (waveAtPlayer)
                {
                    float wave = Mathf.Sin(_animTime * 7.5f) * 18f;
                    if (_characterRig.RightArm != null)
                    {
                        _characterRig.RightArm.localRotation = Quaternion.Euler(-134f, 0f, -16f + wave * 0.35f);
                    }
                    if (_characterRig.RightForearm != null)
                    {
                        _characterRig.RightForearm.localRotation = Quaternion.Euler(-16f, 0f, -12f + wave);
                    }
                }
                else
                {
                    if (_characterRig.LeftForearm != null)
                    {
                        _characterRig.LeftForearm.localRotation = Quaternion.Euler(-10f, 0f, 0f);
                    }
                    if (_characterRig.RightForearm != null)
                    {
                        _characterRig.RightForearm.localRotation = Quaternion.Euler(-10f, 0f, 0f);
                    }
                }
            }
        }

        private void EnsureVisualsBuilt()
        {
            if (_visualRoot != null && _characterRig != null)
            {
                return;
            }

            Transform existing = transform.Find("LinhVisualRoot");
            if (existing != null)
            {
                StylizedCharacterRig existingRig = existing.GetComponentInChildren<StylizedCharacterRig>(true);
                if (existingRig != null)
                {
                    _visualRoot = existing;
                    _characterRig = existingRig;
                    _characterRig.EnableAutoIdleBreathing = false;
                    _visualBaseLocalPos = Vector3.zero;
                    return;
                }

                // Upgrade outdated legacy capsule visuals cleanly
                existing.name = "LinhVisualRoot_Legacy";
                if (Application.isPlaying)
                {
                    Destroy(existing.gameObject);
                }
                else
                {
                    DestroyImmediate(existing.gameObject);
                }
            }

            GameObject rootObj = new GameObject("LinhVisualRoot");
            rootObj.transform.SetParent(transform, false);
            _visualRoot = rootObj.transform;
            _visualBaseLocalPos = Vector3.zero;

            _characterRig = StylizedCharacterBuilder.BuildCharacter(
                _visualRoot,
                CharacterVisualPreset.LinhGirlfriend,
                primaryAccent: null,
                isSeated: false);

            if (_characterRig != null)
            {
                _characterRig.EnableAutoIdleBreathing = false;
            }
        }
    }
}
