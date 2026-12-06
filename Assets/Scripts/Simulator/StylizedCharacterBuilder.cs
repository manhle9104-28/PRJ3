using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace PRJ3.Simulator
{
    /// <summary>
    /// Stylized Vietnamese character archetypes built procedurally with tapered curved lofted meshes
    /// and cached/persisted URP Lit shared materials (mobile-optimized 60 FPS, zero external assets).
    /// </summary>
    public enum CharacterVisualPreset
    {
        ManhSales,
        LinhGirlfriend,
        Receptionist789,
        CafeClient,
        PoliceCsgt,
        PhoVendor,
        Shopkeeper,
        GoldmoonColleague,
        GymTrainer = 8
    }

    /// <summary>
    /// Runtime &amp; Edit-Mode character rig returned by <see cref="StylizedCharacterBuilder.BuildCharacter"/>.
    /// Exposes limb/head/torso pivots, toggleable headgear &amp; held props, natural seated posing,
    /// scooter rider posing, walking stride, gentle idle breathing, and zero-leak accent color updates.
    /// </summary>
    public class StylizedCharacterRig : MonoBehaviour
    {
        [Header("Core Rig References")]
        public Transform Root;
        public Transform Head;
        public Transform Torso;
        public Transform LeftArm;
        public Transform RightArm;
        public Transform LeftLeg;
        public Transform RightLeg;

        [Header("Toggleable Gear & Props")]
        public GameObject HelmetObject;
        public GameObject PropObject;

        [Header("Articulated Sub-Pivots")]
        public Transform LeftForearm;
        public Transform RightForearm;
        public Transform LeftShin;
        public Transform RightShin;

        [Header("Preset & Animation")]
        public CharacterVisualPreset Preset;
        public bool EnableAutoIdleBreathing = true;

        [SerializeField] private Transform _bodyPoseRoot;
        [SerializeField] private Transform _skirtPivot;
        [SerializeField] private Renderer[] _accentRenderers;
        [SerializeField] private float _seatedHipDrop = -0.38f;
        [SerializeField] private Vector3 _torsoBaseLocalPos = new Vector3(0f, 0.89f, 0f);
        [SerializeField] private bool _isSeated;
        [SerializeField] private float _idlePhaseOffset;

        private Quaternion _torsoBaseRot = Quaternion.identity;
        private Quaternion _leftArmBaseRot = Quaternion.Euler(2f, 0f, 5.5f);
        private Quaternion _rightArmBaseRot = Quaternion.Euler(2f, 0f, -5.5f);

        public bool IsSeated => _isSeated;

        internal void InitializeInternal(
            Transform bodyPoseRoot,
            Transform skirtPivot,
            Renderer[] accentRenderers,
            float seatedHipDrop,
            Vector3 torsoBaseLocalPos,
            float idlePhaseOffset)
        {
            _bodyPoseRoot = bodyPoseRoot;
            _skirtPivot = skirtPivot;
            _accentRenderers = accentRenderers;
            _seatedHipDrop = seatedHipDrop;
            _torsoBaseLocalPos = torsoBaseLocalPos;
            _idlePhaseOffset = idlePhaseOffset;
            SyncPoseBasesForCurrentState();
        }

        private static int _nextAwakePhaseSeed;

        private void Awake()
        {
            if (Root == null)
            {
                Root = transform;
            }

            if (Mathf.Approximately(_idlePhaseOffset, 0f))
            {
                _idlePhaseOffset = ((_nextAwakePhaseSeed++) % 29) * 0.41f;
            }

            SyncPoseBasesForCurrentState();
        }

        private void LateUpdate()
        {
            if (Application.isPlaying && EnableAutoIdleBreathing)
            {
                SetIdleBreathing(Time.time + _idlePhaseOffset);
            }
        }

        /// <summary>
        /// Cleanly poses the character seated on a chair/bench (hips lowered to seat cushion height,
        /// thighs angled forward, knees bent vertically so feet rest on floor, arms comfortably forward)
        /// or standing upright.
        /// </summary>
        public void SetSeatedPose(bool seated)
        {
            _isSeated = seated;

            if (_bodyPoseRoot != null)
            {
                _bodyPoseRoot.localPosition = seated ? new Vector3(0f, _seatedHipDrop, 0f) : Vector3.zero;
                _bodyPoseRoot.localRotation = Quaternion.identity;
            }

            if (seated)
            {
                _torsoBaseRot = Quaternion.Euler(4f, 0f, 0f);
                _leftArmBaseRot = Quaternion.Euler(-34f, 10f, 6f);
                _rightArmBaseRot = Quaternion.Euler(-34f, -10f, -6f);

                if (Torso != null)
                {
                    Torso.localPosition = _torsoBaseLocalPos;
                    Torso.localRotation = _torsoBaseRot;
                }

                if (LeftLeg != null) LeftLeg.localRotation = Quaternion.Euler(-86f, -6f, 0f);
                if (RightLeg != null) RightLeg.localRotation = Quaternion.Euler(-86f, 6f, 0f);
                if (LeftShin != null) LeftShin.localRotation = Quaternion.Euler(86f, 0f, 0f);
                if (RightShin != null) RightShin.localRotation = Quaternion.Euler(86f, 0f, 0f);

                if (LeftArm != null) LeftArm.localRotation = _leftArmBaseRot;
                if (RightArm != null) RightArm.localRotation = _rightArmBaseRot;
                if (LeftForearm != null) LeftForearm.localRotation = Quaternion.Euler(-48f, 16f, 0f);
                if (RightForearm != null) RightForearm.localRotation = Quaternion.Euler(-48f, -16f, 0f);

                if (_skirtPivot != null) _skirtPivot.localRotation = Quaternion.Euler(-34f, 0f, 0f);
            }
            else
            {
                _torsoBaseRot = Quaternion.identity;
                _leftArmBaseRot = Quaternion.Euler(2f, 0f, 5.5f);
                _rightArmBaseRot = Quaternion.Euler(2f, 0f, -5.5f);

                if (Torso != null)
                {
                    Torso.localPosition = _torsoBaseLocalPos;
                    Torso.localRotation = _torsoBaseRot;
                }

                if (LeftLeg != null) LeftLeg.localRotation = Quaternion.identity;
                if (RightLeg != null) RightLeg.localRotation = Quaternion.identity;
                if (LeftShin != null) LeftShin.localRotation = Quaternion.identity;
                if (RightShin != null) RightShin.localRotation = Quaternion.identity;

                if (LeftArm != null) LeftArm.localRotation = _leftArmBaseRot;
                if (RightArm != null) RightArm.localRotation = _rightArmBaseRot;
                if (LeftForearm != null) LeftForearm.localRotation = Quaternion.Euler(-10f, 0f, 0f);
                if (RightForearm != null) RightForearm.localRotation = Quaternion.Euler(-10f, 0f, 0f);

                if (_skirtPivot != null) _skirtPivot.localRotation = Quaternion.identity;
            }
        }

        /// <summary>
        /// Poses the character naturally as either a scooter driver gripping handlebars or a pillion passenger.
        /// </summary>
        public void SetScooterRiderPose(bool isPassenger, float steerNormalized = 0f, float time = 0f)
        {
            _isSeated = true;

            if (_bodyPoseRoot != null)
            {
                _bodyPoseRoot.localPosition = new Vector3(0f, _seatedHipDrop, 0f);
                _bodyPoseRoot.localRotation = Quaternion.identity;
            }

            float breathe = Mathf.Sin(time * 2.2f);
            float steerDeg = Mathf.Clamp(steerNormalized, -1f, 1f) * 10f;

            if (isPassenger)
            {
                _torsoBaseRot = Quaternion.Euler(9f, 0f, 0f);
                _leftArmBaseRot = Quaternion.Euler(-44f, 15f, 8f);
                _rightArmBaseRot = Quaternion.Euler(-44f, -15f, -8f);

                if (Torso != null)
                {
                    Torso.localPosition = _torsoBaseLocalPos + new Vector3(0f, breathe * 0.005f, 0f);
                    Torso.localRotation = _torsoBaseRot;
                }

                if (LeftLeg != null) LeftLeg.localRotation = Quaternion.Euler(-58f, -12f, -4f);
                if (RightLeg != null) RightLeg.localRotation = Quaternion.Euler(-58f, 12f, 4f);
                if (LeftShin != null) LeftShin.localRotation = Quaternion.Euler(62f, 0f, 0f);
                if (RightShin != null) RightShin.localRotation = Quaternion.Euler(62f, 0f, 0f);

                if (LeftArm != null) LeftArm.localRotation = _leftArmBaseRot;
                if (RightArm != null) RightArm.localRotation = _rightArmBaseRot;
                if (LeftForearm != null) LeftForearm.localRotation = Quaternion.Euler(-28f, 14f, 0f);
                if (RightForearm != null) RightForearm.localRotation = Quaternion.Euler(-28f, -14f, 0f);

                if (_skirtPivot != null) _skirtPivot.localRotation = Quaternion.Euler(-26f, 0f, 0f);

                if (Head != null)
                {
                    Head.localRotation = Quaternion.Euler(-5f, Mathf.Sin(time * 0.9f) * 7f, 0f);
                }
            }
            else
            {
                _torsoBaseRot = Quaternion.Euler(11f, 0f, 0f);
                _leftArmBaseRot = Quaternion.Euler(-56f + steerDeg * 0.4f, 8f, 6f);
                _rightArmBaseRot = Quaternion.Euler(-56f - steerDeg * 0.4f, -8f, -6f);

                if (Torso != null)
                {
                    Torso.localPosition = _torsoBaseLocalPos + new Vector3(0f, breathe * 0.005f, 0f);
                    Torso.localRotation = _torsoBaseRot;
                }

                if (LeftLeg != null) LeftLeg.localRotation = Quaternion.Euler(-66f, -14f, -4f);
                if (RightLeg != null) RightLeg.localRotation = Quaternion.Euler(-66f, 14f, 4f);
                if (LeftShin != null) LeftShin.localRotation = Quaternion.Euler(68f, 0f, 0f);
                if (RightShin != null) RightShin.localRotation = Quaternion.Euler(68f, 0f, 0f);

                if (LeftArm != null) LeftArm.localRotation = _leftArmBaseRot;
                if (RightArm != null) RightArm.localRotation = _rightArmBaseRot;
                if (LeftForearm != null) LeftForearm.localRotation = Quaternion.Euler(-22f, 8f, 0f);
                if (RightForearm != null) RightForearm.localRotation = Quaternion.Euler(-22f, -8f, 0f);

                if (_skirtPivot != null) _skirtPivot.localRotation = Quaternion.Euler(-26f, 0f, 0f);

                if (Head != null)
                {
                    Head.localRotation = Quaternion.Euler(-8f, steerDeg * 0.6f, 0f);
                }
            }
        }

        /// <summary>
        /// Applies gentle alive breathing, subtle head glance, and relaxed arm sway around the active pose.
        /// </summary>
        public void SetIdleBreathing(float time)
        {
            float breath = Mathf.Sin(time * 2.1f);
            float slowSway = Mathf.Sin(time * 0.72f);

            if (Torso != null)
            {
                Torso.localPosition = _torsoBaseLocalPos + new Vector3(0f, breath * 0.0075f, 0f);
                Torso.localRotation = _torsoBaseRot * Quaternion.Euler(breath * 0.85f, slowSway * 1.0f, 0f);
            }

            if (Head != null)
            {
                float headPitch = Mathf.Sin(time * 1.15f) * 1.6f;
                float headYaw = Mathf.Sin(time * 0.62f) * 4.0f;
                float headRoll = Mathf.Sin(time * 0.88f) * 1.3f;
                Head.localRotation = Quaternion.Euler(headPitch, headYaw, headRoll);
            }

            if (LeftArm != null)
            {
                LeftArm.localRotation = _leftArmBaseRot * Quaternion.Euler(Mathf.Sin(time * 1.45f) * 1.8f, 0f, breath * 1.2f);
            }

            if (RightArm != null)
            {
                RightArm.localRotation = _rightArmBaseRot * Quaternion.Euler(-Mathf.Sin(time * 1.45f) * 1.8f, 0f, -breath * 1.2f);
            }
        }

        /// <summary>
        /// Smooth bipedal walking cycle for moving 3rd-person characters (e.g. co-op teammates).
        /// </summary>
        public void SetWalkingStride(float speedNormalized, float time)
        {
            float spd = Mathf.Clamp01(speedNormalized);
            if (spd < 0.04f)
            {
                if (_isSeated)
                {
                    SetSeatedPose(false);
                }
                SetIdleBreathing(time);
                return;
            }

            if (_isSeated)
            {
                SetSeatedPose(false);
            }

            float phase = time * Mathf.Lerp(6.2f, 9.5f, spd);
            float swing = Mathf.Sin(phase) * (24f * spd);
            float bounce = Mathf.Abs(Mathf.Sin(phase)) * (0.018f * spd);

            if (Torso != null)
            {
                Torso.localPosition = _torsoBaseLocalPos + new Vector3(0f, bounce, 0f);
                Torso.localRotation = Quaternion.Euler(3.5f * spd, -swing * 0.16f, 0f);
            }

            if (LeftLeg != null) LeftLeg.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (RightLeg != null) RightLeg.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            if (LeftShin != null) LeftShin.localRotation = Quaternion.Euler(Mathf.Max(0f, -swing * 0.85f), 0f, 0f);
            if (RightShin != null) RightShin.localRotation = Quaternion.Euler(Mathf.Max(0f, swing * 0.85f), 0f, 0f);

            if (LeftArm != null) LeftArm.localRotation = Quaternion.Euler(-swing * 0.72f, 0f, 5.5f);
            if (RightArm != null) RightArm.localRotation = Quaternion.Euler(swing * 0.72f, 0f, -5.5f);
            if (LeftForearm != null) LeftForearm.localRotation = Quaternion.Euler(-16f - Mathf.Max(0f, swing * 0.45f), 0f, 0f);
            if (RightForearm != null) RightForearm.localRotation = Quaternion.Euler(-16f - Mathf.Max(0f, -swing * 0.45f), 0f, 0f);

            if (Head != null)
            {
                Head.localRotation = Quaternion.Euler(0f, swing * 0.08f, 0f);
            }
        }

        /// <summary>
        /// Updates the character's primary outfit accent (e.g. co-op blazer slot color) using cached shared URP Lit materials.
        /// </summary>
        public void SetAccentColor(Color accentColor, float smoothness = 0.24f)
        {
            if (_accentRenderers == null || _accentRenderers.Length == 0)
            {
                return;
            }

            Material mat = StylizedCharacterBuilder.GetOrCreateSharedColorMaterial(accentColor, 0f, smoothness);
            if (mat == null)
            {
                return;
            }

            for (int i = 0; i < _accentRenderers.Length; i++)
            {
                if (_accentRenderers[i] != null)
                {
                    _accentRenderers[i].sharedMaterial = mat;
                }
            }
        }

        private void SyncPoseBasesForCurrentState()
        {
            if (_isSeated)
            {
                _torsoBaseRot = Quaternion.Euler(4f, 0f, 0f);
                _leftArmBaseRot = Quaternion.Euler(-34f, 10f, 6f);
                _rightArmBaseRot = Quaternion.Euler(-34f, -10f, -6f);
            }
            else
            {
                _torsoBaseRot = Quaternion.identity;
                _leftArmBaseRot = Quaternion.Euler(2f, 0f, 5.5f);
                _rightArmBaseRot = Quaternion.Euler(2f, 0f, -5.5f);
            }
        }
    }

    /// <summary>
    /// Procedural high-craft stylized 3D humanoid character builder for PRJ3 (Unity 6 URP 3D, mobile-optimized).
    /// Constructs smooth tapered curved lofted meshes (sculpted head, neck, expressive eyes/brows, multi-part hair,
    /// contoured torso/waist/collar/lapels, tapered limbs, sculpted shoes, and authentic Vietnamese gear/props)
    /// with ZERO crude boxy blocks, ZERO child colliders, and 100% cached/persisted URP Lit shared materials.
    /// Safe in both Play Mode (in-memory shared caches) and Edit Mode (persisted .mat &amp; .asset meshes).
    /// </summary>
    public static class StylizedCharacterBuilder
    {
        private const string EditorMaterialsDir = "Assets/Materials/Characters";
        private const string EditorMeshesDir = "Assets/Meshes/Characters";

        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");
        private static readonly int SmoothnessProp = Shader.PropertyToID("_Smoothness");
        private static readonly int GlossinessProp = Shader.PropertyToID("_Glossiness");
        private static readonly int MetallicProp = Shader.PropertyToID("_Metallic");
        private static readonly int SurfaceProp = Shader.PropertyToID("_Surface");
        private static readonly int BlendProp = Shader.PropertyToID("_Blend");
        private static readonly int SrcBlendProp = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendProp = Shader.PropertyToID("_DstBlend");
        private static readonly int ZWriteProp = Shader.PropertyToID("_ZWrite");

        private static readonly Dictionary<string, Material> RuntimeMaterials = new Dictionary<string, Material>(64);
        private static readonly Dictionary<string, Mesh> RuntimeMeshes = new Dictionary<string, Mesh>(64);
        private static int _buildSequenceCounter;

#if UNITY_EDITOR
        private static readonly Dictionary<string, Material> EditorMaterials = new Dictionary<string, Material>(64);
        private static readonly Dictionary<string, Mesh> EditorMeshes = new Dictionary<string, Mesh>(64);
        private static bool _createdEditorAssetThisCall;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCaches()
        {
            RuntimeMaterials.Clear();
            RuntimeMeshes.Clear();
            _buildSequenceCounter = 0;
        }

        private readonly struct LoftRing
        {
            public readonly float Pos;
            public readonly float Rx;
            public readonly float Rz;
            public readonly float Ox;
            public readonly float Oz;
            public readonly float Squareness;

            public LoftRing(float pos, float rx, float rz, float ox = 0f, float oz = 0f, float squareness = 0f)
            {
                Pos = pos;
                Rx = rx;
                Rz = rz;
                Ox = ox;
                Oz = oz;
                Squareness = squareness;
            }
        }

        private readonly struct ArcRing
        {
            public readonly float Y;
            public readonly float Rx;
            public readonly float Rz;
            public readonly float Oz;

            public ArcRing(float y, float rx, float rz, float oz = 0f)
            {
                Y = y;
                Rx = rx;
                Rz = rz;
                Oz = oz;
            }
        }

        private sealed class CharacterMaterials
        {
            public Material Skin;
            public Material Hair;
            public Material EyeWhite;
            public Material EyeIris;
            public Material Catchlight;
            public Material Brow;
            public Material Lip;
            public Material Blush;
            public Material PrimaryOutfit;
            public Material SecondaryOutfit;
            public Material TrouserOrSkirt;
            public Material Shoe;
            public Material ShoeSole;
            public Material BeltDark;
            public Material MetalSilver;
            public Material MetalGold;
            public Material TrimAccent;
            public Material HelmetShell;
            public Material HelmetVisor;
            public Material GlassesFrame;
            public Material GlassesLens;
            public Material RedBand;
            public Material WhiteClean;
            public Material WoodWarm;
        }

        /// <summary>
        /// Builds a complete stylized 3D humanoid character under <paramref name="parent"/> for the chosen
        /// Vietnamese preset. Works cleanly in both Edit Mode (persisting shared .mat and .asset meshes)
        /// and Play Mode (reusing cached shared URP Lit materials and meshes).
        /// </summary>
        public static StylizedCharacterRig BuildCharacter(
            Transform parent,
            CharacterVisualPreset preset,
            Color? primaryAccent = null,
            bool isSeated = false)
        {
#if UNITY_EDITOR
            _createdEditorAssetThisCall = false;
#endif
            bool isFemale = preset == CharacterVisualPreset.LinhGirlfriend ||
                            preset == CharacterVisualPreset.Receptionist789 ||
                            preset == CharacterVisualPreset.Shopkeeper;

            CharacterMaterials mats = ResolvePresetMaterials(preset, primaryAccent);

            GameObject rootGo = new GameObject($"StylizedCharacter_{preset}");
            Transform rootTr = rootGo.transform;
            if (parent != null)
            {
                rootTr.SetParent(parent, false);
            }
            rootTr.localPosition = Vector3.zero;
            rootTr.localRotation = Quaternion.identity;
            rootTr.localScale = Vector3.one;

            StylizedCharacterRig rig = rootGo.AddComponent<StylizedCharacterRig>();
            rig.Root = rootTr;
            rig.Preset = preset;

            Transform bodyPoseRoot = CreateEmpty("BodyPoseRoot", rootTr, Vector3.zero);

            float hipY = isFemale ? 0.835f : 0.890f;
            float hipHalfX = isFemale ? 0.074f : 0.086f;
            float seatedDrop = isFemale ? -0.35f : -0.38f;
            float thighLen = isFemale ? 0.398f : 0.425f;
            float shoulderX = isFemale ? 0.148f : 0.172f;
            float shoulderY = isFemale ? 0.468f : 0.515f;
            float upperArmLen = isFemale ? 0.268f : 0.292f;
            float headPivotY = isFemale ? 0.545f : 0.592f;

            List<Renderer> accentRenderers = new List<Renderer>(12);

            // ------------------------------------------------------------------
            // 1. LEGS & SCULPTED SHOES
            // ------------------------------------------------------------------
            Material legMat = (preset == CharacterVisualPreset.LinhGirlfriend) ? mats.Skin : mats.TrouserOrSkirt;
            Material sockOrAnkleMat = (preset == CharacterVisualPreset.LinhGirlfriend) ? mats.Skin : mats.TrouserOrSkirt;
            bool isWideAoDaiTrouser = preset == CharacterVisualPreset.Receptionist789;
            bool isSneaker = preset == CharacterVisualPreset.ManhSales ||
                             preset == CharacterVisualPreset.Shopkeeper ||
                             preset == CharacterVisualPreset.GymTrainer;
            bool isFlatShoe = preset == CharacterVisualPreset.LinhGirlfriend || preset == CharacterVisualPreset.Receptionist789;

            Mesh thighMesh = isFemale
                ? (isWideAoDaiTrouser ? GetMeshAoDaiThigh() : GetMeshThighFemale())
                : GetMeshThighMale();
            Mesh shinMesh = isFemale
                ? (isWideAoDaiTrouser ? GetMeshAoDaiShin() : GetMeshShinFemale())
                : GetMeshShinMale();
            Mesh shoeMesh = isFlatShoe
                ? GetMeshShoeFlat()
                : (isSneaker ? (isFemale ? GetMeshShoeSneakerFemale() : GetMeshShoeSneaker()) : GetMeshShoeDress());
            Mesh soleMesh = GetMeshShoeSole(isFlatShoe);

            rig.LeftLeg = BuildLeg(
                "LeftLeg", bodyPoseRoot, new Vector3(-hipHalfX, hipY, 0f), thighLen,
                thighMesh, shinMesh, shoeMesh, soleMesh,
                legMat, sockOrAnkleMat, mats.Shoe, mats.ShoeSole, isFemale, isFlatShoe,
                out Transform leftShin);
            rig.LeftShin = leftShin;

            rig.RightLeg = BuildLeg(
                "RightLeg", bodyPoseRoot, new Vector3(hipHalfX, hipY, 0f), thighLen,
                thighMesh, shinMesh, shoeMesh, soleMesh,
                legMat, sockOrAnkleMat, mats.Shoe, mats.ShoeSole, isFemale, isFlatShoe,
                out Transform rightShin);
            rig.RightShin = rightShin;

            // ------------------------------------------------------------------
            // 2. TORSO, COLLAR, LAPELS, BELT, SKIRT / AO DAI / APRON
            // ------------------------------------------------------------------
            Transform torsoPivot = CreateEmpty("Torso", bodyPoseRoot, new Vector3(0f, hipY, 0f));
            rig.Torso = torsoPivot;

            Transform skirtPivot = null;
            BuildTorsoOutfit(preset, isFemale, torsoPivot, mats, accentRenderers, out skirtPivot);

            // Smooth tapered organic neck (~0.085m male / ~0.076m female)
            float neckBaseY = isFemale ? (headPivotY - 0.058f) : (headPivotY - 0.082f);
            CreateMeshPart("Neck", torsoPivot, new Vector3(0f, neckBaseY, 0.003f), Quaternion.identity, Vector3.one, GetMeshNeck(isFemale), mats.Skin, true);

            // ------------------------------------------------------------------
            // 3. ARMS, SLEEVES, SCULPTED HANDS, WRISTWATCH & HELD PROP
            // ------------------------------------------------------------------
            bool shortSleeve = preset == CharacterVisualPreset.PhoVendor ||
                               preset == CharacterVisualPreset.Shopkeeper ||
                               preset == CharacterVisualPreset.PoliceCsgt ||
                               preset == CharacterVisualPreset.GymTrainer;
            bool blazerSleeve = preset == CharacterVisualPreset.ManhSales ||
                                preset == CharacterVisualPreset.CafeClient;
            bool accentSleeve = preset == CharacterVisualPreset.ManhSales ||
                                preset == CharacterVisualPreset.LinhGirlfriend ||
                                preset == CharacterVisualPreset.Receptionist789 ||
                                preset == CharacterVisualPreset.CafeClient ||
                                preset == CharacterVisualPreset.PoliceCsgt ||
                                preset == CharacterVisualPreset.GoldmoonColleague ||
                                preset == CharacterVisualPreset.GymTrainer;

            Material upperSleeveMat = accentSleeve ? mats.PrimaryOutfit : mats.SecondaryOutfit;
            Material forearmMat = shortSleeve ? mats.Skin : upperSleeveMat;
            Material cuffMat = blazerSleeve ? mats.SecondaryOutfit : upperSleeveMat;

            rig.LeftArm = BuildArm(
                "LeftArm", torsoPivot, new Vector3(-shoulderX, shoulderY, 0f), isFemale, upperArmLen,
                upperSleeveMat, forearmMat, cuffMat, mats.Skin,
                shortSleeve, blazerSleeve, accentSleeve, accentRenderers,
                addWatch: preset == CharacterVisualPreset.ManhSales || preset == CharacterVisualPreset.CafeClient || preset == CharacterVisualPreset.GymTrainer,
                mats,
                out Transform leftForearm,
                out _);
            rig.LeftForearm = leftForearm;

            rig.RightArm = BuildArm(
                "RightArm", torsoPivot, new Vector3(shoulderX, shoulderY, 0f), isFemale, upperArmLen,
                upperSleeveMat, forearmMat, cuffMat, mats.Skin,
                shortSleeve, blazerSleeve, accentSleeve, accentRenderers,
                addWatch: false,
                mats,
                out Transform rightForearm,
                out Transform rightHandAnchor);
            rig.RightForearm = rightForearm;

            rig.PropObject = BuildPresetProp(preset, rightHandAnchor, mats);

            // ------------------------------------------------------------------
            // 4. SCULPTED HEAD, EXPRESSIVE FACE, MULTI-PART HAIR & HEADGEAR
            // ------------------------------------------------------------------
            Transform headPivot = CreateEmpty("Head", torsoPivot, new Vector3(0f, headPivotY, 0.006f));
            rig.Head = headPivot;

            BuildHeadAndFace(preset, isFemale, headPivot, mats);
            BuildPresetHair(preset, headPivot, mats);
            rig.HelmetObject = BuildPresetHeadgear(preset, headPivot, mats);

            // ------------------------------------------------------------------
            // 5. FINALIZE RIG STATE & INITIAL POSE
            // ------------------------------------------------------------------
            int seq = _buildSequenceCounter++;
            float phaseOffset = ((int)preset * 0.73f) + ((seq % 19) * 0.37f);
            rig.InitializeInternal(
                bodyPoseRoot,
                skirtPivot,
                accentRenderers.ToArray(),
                seatedDrop,
                new Vector3(0f, hipY, 0f),
                phaseOffset);

            rig.SetSeatedPose(isSeated);

#if UNITY_EDITOR
            if (!Application.isPlaying && _createdEditorAssetThisCall)
            {
                AssetDatabase.SaveAssets();
            }
#endif

            return rig;
        }

        // ======================================================================
        // ANATOMICAL SECTION BUILDERS
        // ======================================================================

        private static Transform BuildLeg(
            string name,
            Transform parent,
            Vector3 hipLocalPos,
            float thighLen,
            Mesh thighMesh,
            Mesh shinMesh,
            Mesh shoeMesh,
            Mesh soleMesh,
            Material thighMat,
            Material shinMat,
            Material shoeMat,
            Material soleMat,
            bool isFemale,
            bool isFlatShoe,
            out Transform shinPivot)
        {
            Transform legPivot = CreateEmpty(name, parent, hipLocalPos);
            CreateMeshPart(name + "_Thigh", legPivot, Vector3.zero, Quaternion.identity, Vector3.one, thighMesh, thighMat, true);

            shinPivot = CreateEmpty(name + "_ShinPivot", legPivot, new Vector3(0f, -thighLen, 0f));
            CreateMeshPart(name + "_Shin", shinPivot, Vector3.zero, Quaternion.identity, Vector3.one, shinMesh, shinMat, true);

            // Exact sole-bottom ground contact at Y = 0.000m for both Male (1.72m) and Female (1.60m)
            float soleLocalY = (isFemale && isFlatShoe) ? -0.021f : -0.026f;
            float shoeY = isFemale
                ? (isFlatShoe ? -0.407f : -0.400f)
                : -0.428f;
            Transform shoeRoot = CreateEmpty(name + "_ShoeRoot", shinPivot, new Vector3(0f, shoeY, 0.022f));
            CreateMeshPart(name + "_ShoeUpper", shoeRoot, Vector3.zero, Quaternion.identity, Vector3.one, shoeMesh, shoeMat, true);
            CreateMeshPart(name + "_ShoeSole", shoeRoot, new Vector3(0f, soleLocalY, 0.002f), Quaternion.identity, Vector3.one, soleMesh, soleMat, false);

            return legPivot;
        }

        private static Transform BuildArm(
            string name,
            Transform parent,
            Vector3 shoulderLocalPos,
            bool isFemale,
            float upperArmLen,
            Material upperMat,
            Material forearmMat,
            Material cuffMat,
            Material skinMat,
            bool shortSleeve,
            bool blazerSleeve,
            bool trackAccent,
            List<Renderer> accentRenderers,
            bool addWatch,
            CharacterMaterials mats,
            out Transform forearmPivot,
            out Transform handAnchor)
        {
            Transform armPivot = CreateEmpty(name, parent, shoulderLocalPos);

            Mesh upperMesh = isFemale ? GetMeshUpperArmFemale() : GetMeshUpperArmMale();
            if (shortSleeve)
            {
                // Short-sleeve cuff wraps upper half of upper arm, smooth skin extends cleanly to elbow
                Renderer sleeveR = CreateMeshPart(name + "_ShortSleeve", armPivot, Vector3.zero, Quaternion.identity, Vector3.one,
                    isFemale ? GetMeshShortSleeveFemale() : GetMeshShortSleeveMale(), upperMat, true);
                if (trackAccent) accentRenderers.Add(sleeveR);

                CreateMeshPart(name + "_UpperBare", armPivot, Vector3.zero, Quaternion.identity, Vector3.one, upperMesh, skinMat, true);
            }
            else
            {
                Renderer upperR = CreateMeshPart(name + "_Upper", armPivot, Vector3.zero, Quaternion.identity, Vector3.one, upperMesh, upperMat, true);
                if (trackAccent) accentRenderers.Add(upperR);
            }

            forearmPivot = CreateEmpty(name + "_ForearmPivot", armPivot, new Vector3(0f, -upperArmLen, 0f));
            Mesh forearmMesh = isFemale ? GetMeshForearmFemale() : GetMeshForearmMale();
            Renderer forearmR = CreateMeshPart(name + "_Forearm", forearmPivot, Vector3.zero, Quaternion.identity, Vector3.one, forearmMesh, forearmMat, true);
            if (trackAccent && !shortSleeve) accentRenderers.Add(forearmR);

            float wristY = isFemale ? -0.235f : -0.258f;

            // Crisp dress-shirt cuff peeking subtly out of blazer sleeve
            if (blazerSleeve)
            {
                CreateMeshPart(name + "_ShirtCuff", forearmPivot, new Vector3(0f, wristY + 0.015f, 0f), Quaternion.identity, Vector3.one,
                    GetMeshWristCuff(), cuffMat, false);
            }

            // Silver dress wristwatch / sport watch on left wrist
            if (addWatch)
            {
                CreateMeshPart(name + "_WatchBand", forearmPivot, new Vector3(0f, wristY + 0.002f, 0f), Quaternion.identity, Vector3.one,
                    GetMeshWatchBand(), mats.MetalSilver, false);
                CreateMeshPart(name + "_WatchDial", forearmPivot, new Vector3(-0.022f, wristY + 0.002f, 0.014f), Quaternion.Euler(0f, -55f, 0f), Vector3.one,
                    GetMeshWatchDial(), mats.WhiteClean, false);
            }

            // Sculpted rounded hand
            Mesh handMesh = isFemale ? GetMeshHandFemale() : GetMeshHandMale();
            CreateMeshPart(name + "_Hand", forearmPivot, new Vector3(0f, wristY - 0.003f, 0.005f), Quaternion.identity, Vector3.one, handMesh, skinMat, true);

            handAnchor = CreateEmpty(name + "_HandAnchor", forearmPivot, new Vector3(0f, wristY - (isFemale ? 0.056f : 0.062f), 0.026f));
            return armPivot;
        }

        private static void BuildTorsoOutfit(
            CharacterVisualPreset preset,
            bool isFemale,
            Transform torsoPivot,
            CharacterMaterials mats,
            List<Renderer> accentRenderers,
            out Transform skirtPivot)
        {
            skirtPivot = null;

            switch (preset)
            {
                case CharacterVisualPreset.ManhSales:
                case CharacterVisualPreset.CafeClient:
                {
                    // Tailored blazer body + crisp white/pale-blue dress shirt V-front + lapels + slim tie + belt
                    Renderer jacketR = CreateMeshPart("BlazerTorso", torsoPivot, Vector3.zero, Quaternion.identity, Vector3.one,
                        GetMeshTorsoMaleBlazer(), mats.PrimaryOutfit, true);
                    accentRenderers.Add(jacketR);

                    // Crisp dress shirt chest insert visible in blazer V-opening
                    CreateMeshPart("ShirtFrontV", torsoPivot, new Vector3(0f, 0.305f, 0.048f), Quaternion.identity, Vector3.one,
                        GetMeshShirtFrontInsert(), mats.SecondaryOutfit, false);

                    // Contoured shirt collar around neck
                    CreateMeshPart("ShirtCollar", torsoPivot, new Vector3(0f, 0.525f, 0.004f), Quaternion.identity, Vector3.one,
                        GetMeshShirtCollar(false), mats.SecondaryOutfit, false);

                    // Sculpted blazer lapels framing the V-chest
                    Renderer lapelL = CreateMeshPart("BlazerLapelL", torsoPivot, new Vector3(-0.046f, 0.388f, 0.086f), Quaternion.Euler(4f, -18f, -14f), Vector3.one,
                        GetMeshBlazerLapel(), mats.PrimaryOutfit, false);
                    Renderer lapelR = CreateMeshPart("BlazerLapelR", torsoPivot, new Vector3(0.046f, 0.388f, 0.086f), Quaternion.Euler(4f, 18f, 14f), Vector3.one,
                        GetMeshBlazerLapel(), mats.PrimaryOutfit, false);
                    accentRenderers.Add(lapelL);
                    accentRenderers.Add(lapelR);

                    // Slim executive tie + knot
                    CreateMeshPart("TieKnot", torsoPivot, new Vector3(0f, 0.495f, 0.082f), Quaternion.identity, Vector3.one,
                        GetMeshTieKnot(), mats.TrimAccent, false);
                    CreateMeshPart("TieBlade", torsoPivot, new Vector3(0f, 0.355f, 0.097f), Quaternion.Euler(-3f, 0f, 0f), Vector3.one,
                        GetMeshTieBlade(), mats.TrimAccent, false);

                    // Leather belt & silver buckle
                    CreateMeshPart("BeltBand", torsoPivot, new Vector3(0f, 0.085f, 0f), Quaternion.identity, Vector3.one,
                        GetMeshBeltBand(false), mats.BeltDark, false);
                    CreateMeshPart("BeltBuckle", torsoPivot, new Vector3(0f, 0.085f, 0.094f), Quaternion.identity, Vector3.one,
                        GetMeshBuckle(), mats.MetalSilver, false);
                    break;
                }

                case CharacterVisualPreset.LinhGirlfriend:
                {
                    // Cream A-line fitted bodice
                    CreateMeshPart("DressBodice", torsoPivot, Vector3.zero, Quaternion.identity, Vector3.one,
                        GetMeshTorsoFemaleDress(), mats.SecondaryOutfit, true);

                    // Soft flared A-line dress skirt pivoted at waist so sitting drapes forward cleanly
                    skirtPivot = CreateEmpty("DressSkirtPivot", torsoPivot, new Vector3(0f, 0.110f, 0f));
                    CreateMeshPart("DressSkirt", skirtPivot, Vector3.zero, Quaternion.identity, Vector3.one,
                        GetMeshSkirtALine(), mats.SecondaryOutfit, true);

                    // Soft pastel rose/peach open-front knit cardigan shell hugging back, shoulders & sides
                    Renderer cardiganR = CreateMeshPart("CardiganShell", torsoPivot, new Vector3(0f, 0.015f, -0.002f), Quaternion.identity, Vector3.one,
                        GetMeshLinhCardiganShell(), mats.PrimaryOutfit, true);
                    accentRenderers.Add(cardiganR);

                    // Soft curved cardigan shawl collar trim
                    Renderer collarTrimR = CreateMeshPart("CardiganCollarTrim", torsoPivot, new Vector3(0f, 0.468f, 0.003f), Quaternion.identity, Vector3.one,
                        GetMeshShirtCollar(true), mats.PrimaryOutfit, false);
                    accentRenderers.Add(collarTrimR);

                    // Subtle rose waist ribbon belt
                    Renderer ribbonR = CreateMeshPart("WaistRibbon", torsoPivot, new Vector3(0f, 0.112f, 0.003f), Quaternion.identity, Vector3.one,
                        GetMeshBeltBand(true), mats.TrimAccent, false);
                    accentRenderers.Add(ribbonR);
                    break;
                }

                case CharacterVisualPreset.Receptionist789:
                {
                    // Elegant Vietnamese Coral-Red & Ivory Ao Dai fitted tunic
                    Renderer bodiceR = CreateMeshPart("AoDaiBodice", torsoPivot, Vector3.zero, Quaternion.identity, Vector3.one,
                        GetMeshTorsoFemaleDress(), mats.PrimaryOutfit, true);
                    accentRenderers.Add(bodiceR);

                    // Standing ivory-trimmed Mandarin collar
                    CreateMeshPart("AoDaiMandarinCollar", torsoPivot, new Vector3(0f, 0.486f, 0.003f), Quaternion.identity, Vector3.one,
                        GetMeshMandarinCollar(), mats.SecondaryOutfit, false);

                    // Gold reception brooch on left lapel/chest
                    CreateMeshPart("ReceptionBrooch", torsoPivot, new Vector3(0.048f, 0.360f, 0.088f), Quaternion.Euler(14f, 12f, 0f), Vector3.one,
                        GetMeshSmallBadge(), mats.MetalGold, false);

                    // Graceful flowing front & back Ao Dai silk panels over ivory wide silk trousers
                    skirtPivot = CreateEmpty("AoDaiFrontPanelPivot", torsoPivot, new Vector3(0f, 0.090f, 0.004f));
                    Renderer frontPanelR = CreateMeshPart("AoDaiPanelFront", skirtPivot, Vector3.zero, Quaternion.identity, Vector3.one,
                        GetMeshAoDaiPanelFront(), mats.PrimaryOutfit, true);
                    accentRenderers.Add(frontPanelR);

                    Renderer backPanelR = CreateMeshPart("AoDaiPanelBack", torsoPivot, new Vector3(0f, 0.090f, -0.004f), Quaternion.identity, Vector3.one,
                        GetMeshAoDaiPanelBack(), mats.PrimaryOutfit, true);
                    accentRenderers.Add(backPanelR);
                    break;
                }

                case CharacterVisualPreset.PoliceCsgt:
                {
                    // Authentic Vietnamese CSGT Khaki-Yellow Uniform Shirt
                    Renderer uniformR = CreateMeshPart("CsgtUniformShirt", torsoPivot, Vector3.zero, Quaternion.identity, Vector3.one,
                        GetMeshTorsoMaleShirt(), mats.PrimaryOutfit, true);
                    accentRenderers.Add(uniformR);

                    // Structured khaki shirt collar + iconic crimson-red CSGT collar tabs (tiet co do)
                    CreateMeshPart("CsgtCollar", torsoPivot, new Vector3(0f, 0.525f, 0.004f), Quaternion.identity, Vector3.one,
                        GetMeshShirtCollar(false), mats.PrimaryOutfit, false);
                    CreateMeshPart("CollarTabL", torsoPivot, new Vector3(-0.048f, 0.498f, 0.064f), Quaternion.Euler(22f, -24f, -14f), Vector3.one,
                        GetMeshCollarTab(), mats.RedBand, false);
                    CreateMeshPart("CollarTabR", torsoPivot, new Vector3(0.048f, 0.498f, 0.064f), Quaternion.Euler(22f, 24f, 14f), Vector3.one,
                        GetMeshCollarTab(), mats.RedBand, false);

                    // Shoulder epaulettes with red trim & gold rank insignia
                    CreateMeshPart("EpauletteL", torsoPivot, new Vector3(-0.122f, 0.530f, 0f), Quaternion.Euler(0f, 0f, 12f), Vector3.one,
                        GetMeshEpaulette(), mats.RedBand, false);
                    CreateMeshPart("EpauletteR", torsoPivot, new Vector3(0.122f, 0.530f, 0f), Quaternion.Euler(0f, 0f, -12f), Vector3.one,
                        GetMeshEpaulette(), mats.RedBand, false);
                    CreateMeshPart("EpauletteStarL", torsoPivot, new Vector3(-0.122f, 0.541f, 0f), Quaternion.identity, Vector3.one,
                        GetMeshSmallBadge(), mats.MetalGold, false);
                    CreateMeshPart("EpauletteStarR", torsoPivot, new Vector3(0.122f, 0.541f, 0f), Quaternion.identity, Vector3.one,
                        GetMeshSmallBadge(), mats.MetalGold, false);

                    // Gold CSGT chest nameplate & badge + tie
                    CreateMeshPart("CsgtTie", torsoPivot, new Vector3(0f, 0.365f, 0.094f), Quaternion.Euler(-3f, 0f, 0f), Vector3.one,
                        GetMeshTieBlade(), mats.TrouserOrSkirt, false);
                    CreateMeshPart("CsgtBadge", torsoPivot, new Vector3(0.060f, 0.398f, 0.096f), Quaternion.Euler(6f, 14f, 0f), Vector3.one,
                        GetMeshSmallBadge(), mats.MetalGold, false);

                    // Dark leather police duty belt & brass buckle
                    CreateMeshPart("DutyBelt", torsoPivot, new Vector3(0f, 0.085f, 0f), Quaternion.identity, Vector3.one,
                        GetMeshBeltBand(false), mats.BeltDark, false);
                    CreateMeshPart("DutyBuckle", torsoPivot, new Vector3(0f, 0.085f, 0.094f), Quaternion.identity, Vector3.one,
                        GetMeshBuckle(), mats.MetalGold, false);
                    break;
                }

                case CharacterVisualPreset.PhoVendor:
                case CharacterVisualPreset.Shopkeeper:
                {
                    // Clean casual shirt under full curved vendor/shopkeeper apron
                    Mesh baseTorso = isFemale ? GetMeshTorsoFemaleDress() : GetMeshTorsoMaleShirt();
                    CreateMeshPart("CasualShirt", torsoPivot, Vector3.zero, Quaternion.identity, Vector3.one,
                        baseTorso, mats.SecondaryOutfit, true);

                    CreateMeshPart("ShirtCollar", torsoPivot, new Vector3(0f, isFemale ? 0.470f : 0.522f, 0.004f), Quaternion.identity, Vector3.one,
                        GetMeshShirtCollar(isFemale), mats.SecondaryOutfit, false);

                    // Curved bib + skirt apron hugging the front torso
                    Renderer apronR = CreateMeshPart("VendorApron", torsoPivot, Vector3.zero, Quaternion.identity, Vector3.one,
                        GetMeshApron(isFemale), mats.PrimaryOutfit, true);
                    accentRenderers.Add(apronR);

                    // Apron waist tie band
                    Renderer tieBandR = CreateMeshPart("ApronTieBand", torsoPivot, new Vector3(0f, isFemale ? 0.110f : 0.092f, 0f), Quaternion.identity, Vector3.one,
                        GetMeshBeltBand(isFemale), mats.PrimaryOutfit, false);
                    accentRenderers.Add(tieBandR);

                    // Front pocket detail on apron
                    CreateMeshPart("ApronPocket", torsoPivot, new Vector3(0f, 0.025f, isFemale ? 0.098f : 0.104f), Quaternion.identity, Vector3.one,
                        GetMeshApronPocket(), mats.TrimAccent, false);
                    break;
                }

                case CharacterVisualPreset.GymTrainer:
                {
                    // Sporty dark-charcoal & emerald athletic polo + coach whistle & stopwatch lanyard
                    Renderer poloR = CreateMeshPart("GymTrainerPolo", torsoPivot, Vector3.zero, Quaternion.identity, Vector3.one,
                        GetMeshTorsoMaleShirt(), mats.PrimaryOutfit, true);
                    accentRenderers.Add(poloR);

                    CreateMeshPart("PoloCollarEmerald", torsoPivot, new Vector3(0f, 0.525f, 0.004f), Quaternion.identity, Vector3.one,
                        GetMeshShirtCollar(false), mats.TrimAccent, false);
                    CreateMeshPart("PoloPlacket", torsoPivot, new Vector3(0f, 0.425f, 0.092f), Quaternion.Euler(-4f, 0f, 0f), Vector3.one,
                        GetMeshPoloPlacket(), mats.TrimAccent, false);
                    CreateMeshPart("GymChestCrest", torsoPivot, new Vector3(0.058f, 0.398f, 0.096f), Quaternion.Euler(6f, 14f, 0f), Vector3.one,
                        GetMeshSmallBadge(), mats.TrimAccent, false);

                    // Sporty lanyard + metallic coach whistle & stopwatch accent on chest
                    CreateMeshPart("WhistleCordL", torsoPivot, new Vector3(-0.025f, 0.424f, 0.086f), Quaternion.Euler(14f, 0f, -15f), Vector3.one,
                        GetMeshThinRod(0.19f, 0.0042f, "TrainerCord"), mats.TrimAccent, false);
                    CreateMeshPart("WhistleCordR", torsoPivot, new Vector3(0.025f, 0.424f, 0.086f), Quaternion.Euler(14f, 0f, 15f), Vector3.one,
                        GetMeshThinRod(0.19f, 0.0042f, "TrainerCord"), mats.TrimAccent, false);
                    CreateMeshPart("CoachWhistle", torsoPivot, new Vector3(-0.006f, 0.312f, 0.103f), Quaternion.Euler(0f, 22f, -18f), Vector3.one,
                        GetMeshCoachWhistle(), mats.MetalSilver, false);
                    CreateMeshPart("CoachStopwatch", torsoPivot, new Vector3(0.024f, 0.296f, 0.101f), Quaternion.Euler(-6f, 8f, 0f), Vector3.one,
                        GetMeshStopwatch(), mats.MetalGold, false);

                    // Athletic track waistband + emerald accent tab
                    CreateMeshPart("TrackWaistband", torsoPivot, new Vector3(0f, 0.085f, 0f), Quaternion.identity, Vector3.one,
                        GetMeshBeltBand(false), mats.BeltDark, false);
                    CreateMeshPart("TrackDrawstringTab", torsoPivot, new Vector3(0f, 0.085f, 0.094f), Quaternion.identity, Vector3.one,
                        GetMeshBuckle(), mats.TrimAccent, false);
                    break;
                }

                case CharacterVisualPreset.GoldmoonColleague:
                default:
                {
                    // Smart-casual Goldmoon office button-down shirt + collar + Goldmoon lanyard ID card + belt
                    Renderer shirtR = CreateMeshPart("OfficeShirt", torsoPivot, Vector3.zero, Quaternion.identity, Vector3.one,
                        GetMeshTorsoMaleShirt(), mats.PrimaryOutfit, true);
                    accentRenderers.Add(shirtR);

                    Renderer collarR = CreateMeshPart("OfficeCollar", torsoPivot, new Vector3(0f, 0.525f, 0.004f), Quaternion.identity, Vector3.one,
                        GetMeshShirtCollar(false), mats.PrimaryOutfit, false);
                    accentRenderers.Add(collarR);

                    // Goldmoon navy lanyard + white/gold staff ID badge on chest
                    CreateMeshPart("LanyardStrapL", torsoPivot, new Vector3(-0.026f, 0.425f, 0.086f), Quaternion.Euler(14f, 0f, -15f), Vector3.one,
                        GetMeshThinRod(0.19f, 0.0048f, "LanyardStrap"), mats.TrimAccent, false);
                    CreateMeshPart("LanyardStrapR", torsoPivot, new Vector3(0.026f, 0.425f, 0.086f), Quaternion.Euler(14f, 0f, 15f), Vector3.one,
                        GetMeshThinRod(0.19f, 0.0048f, "LanyardStrap"), mats.TrimAccent, false);
                    CreateMeshPart("IdBadgeCard", torsoPivot, new Vector3(0f, 0.300f, 0.101f), Quaternion.Euler(-4f, 0f, 0f), Vector3.one,
                        GetMeshIdCard(), mats.WhiteClean, false);
                    CreateMeshPart("IdBadgeGoldStripe", torsoPivot, new Vector3(0f, 0.320f, 0.106f), Quaternion.Euler(-4f, 0f, 0f), Vector3.one,
                        GetMeshSmallBadge(), mats.MetalGold, false);

                    CreateMeshPart("OfficeBelt", torsoPivot, new Vector3(0f, 0.085f, 0f), Quaternion.identity, Vector3.one,
                        GetMeshBeltBand(false), mats.BeltDark, false);
                    CreateMeshPart("OfficeBuckle", torsoPivot, new Vector3(0f, 0.085f, 0.094f), Quaternion.identity, Vector3.one,
                        GetMeshBuckle(), mats.MetalSilver, false);
                    break;
                }
            }
        }

        private static void BuildHeadAndFace(
            CharacterVisualPreset preset,
            bool isFemale,
            Transform headPivot,
            CharacterMaterials mats)
        {
            Mesh headMesh = isFemale ? GetMeshHeadFemale() : GetMeshHeadMale();
            CreateMeshPart("HeadSculpt", headPivot, Vector3.zero, Quaternion.identity, Vector3.one, headMesh, mats.Skin, true);

            // Soft contoured ears flush against refined head width (0.083m male / 0.077m female)
            float earX = isFemale ? 0.076f : 0.082f;
            float earY = isFemale ? 0.102f : 0.110f;
            Mesh earMesh = GetMeshEar();
            CreateMeshPart("EarL", headPivot, new Vector3(-earX, earY, -0.006f), Quaternion.Euler(0f, -12f, 6f), Vector3.one, earMesh, mats.Skin, false);
            CreateMeshPart("EarR", headPivot, new Vector3(earX, earY, -0.006f), Quaternion.Euler(0f, 12f, -6f), Vector3.one, earMesh, mats.Skin, false);

            // Gentle sculpted nose bridge/tip
            float faceZ = isFemale ? 0.078f : 0.085f;
            float eyeY = isFemale ? 0.110f : 0.118f;
            float eyeX = isFemale ? 0.029f : 0.031f;
            CreateMeshPart("Nose", headPivot, new Vector3(0f, eyeY - (isFemale ? 0.020f : 0.021f), faceZ + 0.011f), Quaternion.Euler(10f, 0f, 0f), Vector3.one,
                GetMeshNose(isFemale), mats.Skin, false);

            // Expressive layered eyes (white sclera + rich dark iris + bright specular catchlight)
            Mesh scleraMesh = GetMeshEyeSclera(isFemale);
            Mesh irisMesh = GetMeshEyeIris(isFemale);
            Mesh catchMesh = GetMeshEyeCatchlight();

            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "L" : "R";
                float x = side * eyeX;
                Quaternion eyeTilt = Quaternion.Euler(0f, side * 14f, 0f);

                CreateMeshPart("EyeWhite_" + tag, headPivot, new Vector3(x, eyeY, faceZ - 0.001f), eyeTilt, Vector3.one, scleraMesh, mats.EyeWhite, false);
                CreateMeshPart("EyeIris_" + tag, headPivot, new Vector3(x * 0.99f, eyeY, faceZ + 0.004f), eyeTilt, Vector3.one, irisMesh, mats.EyeIris, false);
                CreateMeshPart("EyeCatchlight_" + tag, headPivot, new Vector3(x - side * 0.0036f, eyeY + 0.0038f, faceZ + 0.0102f), eyeTilt, Vector3.one, catchMesh, mats.Catchlight, false);

                // Subtle sculpted eyebrows
                float browRoll = isFemale ? -side * 7f : (preset == CharacterVisualPreset.PoliceCsgt ? side * 5f : -side * 3f);
                CreateMeshPart("Eyebrow_" + tag, headPivot, new Vector3(x, eyeY + (isFemale ? 0.022f : 0.024f), faceZ + 0.003f),
                    Quaternion.Euler(0f, side * 14f, browRoll), Vector3.one, GetMeshEyebrow(isFemale), mats.Brow, false);
            }

            // Warm subtle smile/mouth contour (positioned flush on lower face surface)
            CreateMeshPart("Mouth", headPivot, new Vector3(0f, eyeY - (isFemale ? 0.050f : 0.052f), faceZ + 0.004f), Quaternion.identity, Vector3.one,
                GetMeshMouth(isFemale), mats.Lip, false);

            // Subtle warm cheek blush for Linh & Receptionist (flush on cheekbone contour)
            if (preset == CharacterVisualPreset.LinhGirlfriend || preset == CharacterVisualPreset.Receptionist789)
            {
                Mesh blushMesh = GetMeshBlushOval();
                CreateMeshPart("BlushL", headPivot, new Vector3(-0.045f, eyeY - 0.022f, faceZ - 0.005f), Quaternion.Euler(0f, -34f, 0f), Vector3.one, blushMesh, mats.Blush, false);
                CreateMeshPart("BlushR", headPivot, new Vector3(0.045f, eyeY - 0.022f, faceZ - 0.005f), Quaternion.Euler(0f, 34f, 0f), Vector3.one, blushMesh, mats.Blush, false);
            }

            // Sleek thin-rimmed business spectacles for CafeClient
            if (preset == CharacterVisualPreset.CafeClient)
            {
                BuildGlasses(headPivot, eyeX, eyeY, faceZ + 0.014f, mats);
            }
        }

        private static void BuildGlasses(Transform headPivot, float eyeX, float eyeY, float z, CharacterMaterials mats)
        {
            Transform glassesRoot = CreateEmpty("BusinessGlasses", headPivot, new Vector3(0f, eyeY, z));
            Mesh rimMesh = GetMeshGlassesRim();
            Mesh lensMesh = GetMeshGlassesLens();

            CreateMeshPart("RimL", glassesRoot, new Vector3(-eyeX, 0f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.one, rimMesh, mats.GlassesFrame, false);
            CreateMeshPart("RimR", glassesRoot, new Vector3(eyeX, 0f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.one, rimMesh, mats.GlassesFrame, false);
            CreateMeshPart("LensL", glassesRoot, new Vector3(-eyeX, 0f, 0f), Quaternion.identity, Vector3.one, lensMesh, mats.GlassesLens, false);
            CreateMeshPart("LensR", glassesRoot, new Vector3(eyeX, 0f, 0f), Quaternion.identity, Vector3.one, lensMesh, mats.GlassesLens, false);

            // Curved nose bridge & sleek side temples fitted to 0.166m head width
            CreateMeshPart("Bridge", glassesRoot, new Vector3(0f, 0.004f, 0.002f), Quaternion.Euler(0f, 0f, 90f), Vector3.one,
                GetMeshThinRod(0.019f, 0.0028f, "GlassesBridge"), mats.GlassesFrame, false);
            CreateMeshPart("TempleL", glassesRoot, new Vector3(-0.066f, 0.002f, -0.048f), Quaternion.Euler(90f, 10f, 0f), Vector3.one,
                GetMeshThinRod(0.098f, 0.0026f, "GlassesTemple"), mats.GlassesFrame, false);
            CreateMeshPart("TempleR", glassesRoot, new Vector3(0.066f, 0.002f, -0.048f), Quaternion.Euler(90f, -10f, 0f), Vector3.one,
                GetMeshThinRod(0.098f, 0.0026f, "GlassesTemple"), mats.GlassesFrame, false);
        }

        private static void BuildPresetHair(CharacterVisualPreset preset, Transform headPivot, CharacterMaterials mats)
        {
            switch (preset)
            {
                case CharacterVisualPreset.LinhGirlfriend:
                {
                    // Full 360° upper crown dome + back/sides wrap + wispy bangs + cheek locks + flowing back drape + half-up ponytail
                    CreateMeshPart("HairTopDome", headPivot, new Vector3(0f, 0.006f, -0.005f), Quaternion.Euler(-10f, 0f, 0f), Vector3.one,
                        GetMeshHairTopDomeFemale(), mats.Hair, true);
                    CreateMeshPart("HairCrown", headPivot, new Vector3(0f, 0.008f, -0.005f), Quaternion.identity, Vector3.one,
                        GetMeshHairCrownFemale(), mats.Hair, true);
                    CreateMeshPart("HairBangMain", headPivot, new Vector3(-0.014f, 0.180f, 0.058f), Quaternion.Euler(14f, -12f, -18f), Vector3.one,
                        GetMeshHairBangSweep(), mats.Hair, false);
                    CreateMeshPart("HairBangAccent", headPivot, new Vector3(0.042f, 0.173f, 0.055f), Quaternion.Euler(16f, 22f, 24f), new Vector3(0.76f, 0.85f, 0.85f),
                        GetMeshHairBangSweep(), mats.Hair, false);
                    CreateMeshPart("HairSideLockL", headPivot, new Vector3(-0.075f, 0.122f, 0.019f), Quaternion.Euler(4f, 0f, 6f), Vector3.one,
                        GetMeshHairSideLock(), mats.Hair, true);
                    CreateMeshPart("HairSideLockR", headPivot, new Vector3(0.075f, 0.122f, 0.019f), Quaternion.Euler(4f, 0f, -6f), Vector3.one,
                        GetMeshHairSideLock(), mats.Hair, true);
                    CreateMeshPart("HairBackFlow", headPivot, new Vector3(0f, 0.130f, -0.046f), Quaternion.Euler(8f, 0f, 0f), Vector3.one,
                        GetMeshHairBackFlow(), mats.Hair, true);
                    CreateMeshPart("HairPonytail", headPivot, new Vector3(0f, 0.138f, -0.096f), Quaternion.Euler(18f, 0f, 0f), Vector3.one,
                        GetMeshHairPonytail(), mats.Hair, true);
                    CreateMeshPart("HairRibbonTie", headPivot, new Vector3(0f, 0.144f, -0.091f), Quaternion.Euler(20f, 0f, 0f), Vector3.one,
                        GetMeshHairScrunchie(), mats.PrimaryOutfit, false);
                    break;
                }

                case CharacterVisualPreset.Receptionist789:
                {
                    // Sleek parted corporate crown + polished chignon bun + gold hairpin
                    CreateMeshPart("HairTopDome", headPivot, new Vector3(0f, 0.006f, -0.004f), Quaternion.Euler(-10f, 0f, 0f), Vector3.one,
                        GetMeshHairTopDomeFemale(), mats.Hair, true);
                    CreateMeshPart("HairCrown", headPivot, new Vector3(0f, 0.008f, -0.004f), Quaternion.identity, Vector3.one,
                        GetMeshHairCrownFemale(), mats.Hair, true);
                    CreateMeshPart("HairSleekBangL", headPivot, new Vector3(-0.032f, 0.172f, 0.056f), Quaternion.Euler(10f, -20f, -22f), new Vector3(0.85f, 0.80f, 0.85f),
                        GetMeshHairBangSweep(), mats.Hair, false);
                    CreateMeshPart("HairSleekBangR", headPivot, new Vector3(0.039f, 0.170f, 0.054f), Quaternion.Euler(10f, 24f, 22f), new Vector3(0.75f, 0.78f, 0.82f),
                        GetMeshHairBangSweep(), mats.Hair, false);
                    CreateMeshPart("HairChignonBun", headPivot, new Vector3(0f, 0.118f, -0.102f), Quaternion.identity, Vector3.one,
                        GetMeshHairBun(), mats.Hair, true);
                    CreateMeshPart("HairGoldBand", headPivot, new Vector3(0f, 0.118f, -0.091f), Quaternion.identity, Vector3.one,
                        GetMeshHairScrunchie(), mats.MetalGold, false);
                    break;
                }

                case CharacterVisualPreset.Shopkeeper:
                {
                    // Friendly tied-back hair with soft bangs + neat low bun
                    CreateMeshPart("HairTopDome", headPivot, new Vector3(0f, 0.006f, -0.004f), Quaternion.Euler(-10f, 0f, 0f), Vector3.one,
                        GetMeshHairTopDomeFemale(), mats.Hair, true);
                    CreateMeshPart("HairCrown", headPivot, new Vector3(0f, 0.008f, -0.004f), Quaternion.identity, Vector3.one,
                        GetMeshHairCrownFemale(), mats.Hair, true);
                    CreateMeshPart("HairBang", headPivot, new Vector3(-0.010f, 0.178f, 0.058f), Quaternion.Euler(14f, -8f, -12f), Vector3.one,
                        GetMeshHairBangSweep(), mats.Hair, false);
                    CreateMeshPart("HairLowBun", headPivot, new Vector3(0f, 0.096f, -0.099f), Quaternion.identity, new Vector3(0.92f, 0.92f, 0.92f),
                        GetMeshHairBun(), mats.Hair, true);
                    break;
                }

                case CharacterVisualPreset.ManhSales:
                case CharacterVisualPreset.CafeClient:
                case CharacterVisualPreset.GoldmoonColleague:
                case CharacterVisualPreset.GymTrainer:
                {
                    // Neat modern Vietnamese side-parted hairstyle with full top dome, sculpted volume & clean nape
                    CreateMeshPart("HairTopDome", headPivot, new Vector3(0f, 0.005f, -0.004f), Quaternion.Euler(-10f, 0f, 0f), Vector3.one,
                        GetMeshHairTopDomeMale(), mats.Hair, true);
                    CreateMeshPart("HairCap", headPivot, new Vector3(0f, 0.005f, -0.004f), Quaternion.identity, Vector3.one,
                        GetMeshHairCrownMale(), mats.Hair, true);
                    float sweepFlip = preset == CharacterVisualPreset.CafeClient ? -1f : 1f;
                    CreateMeshPart("HairSidePartTop", headPivot, new Vector3(0.010f * sweepFlip, 0.210f, 0.028f),
                        Quaternion.Euler(-8f, 10f * sweepFlip, -10f * sweepFlip), Vector3.one,
                        GetMeshMaleHairCrest(), mats.Hair, true);
                    CreateMeshPart("HairFringeSweep", headPivot, new Vector3(-0.018f * sweepFlip, 0.184f, 0.064f),
                        Quaternion.Euler(14f, -14f * sweepFlip, -16f * sweepFlip), new Vector3(0.86f, 0.72f, 0.80f),
                        GetMeshHairBangSweep(), mats.Hair, false);
                    break;
                }

                case CharacterVisualPreset.PoliceCsgt:
                case CharacterVisualPreset.PhoVendor:
                default:
                {
                    // Clean short neat cropped hair (sits neatly under CSGT képi cap without poking through!)
                    CreateMeshPart("HairTopDome", headPivot, new Vector3(0f, 0.003f, -0.003f), Quaternion.Euler(-10f, 0f, 0f), new Vector3(0.98f, 0.96f, 0.98f),
                        GetMeshHairTopDomeMale(), mats.Hair, true);
                    CreateMeshPart("HairShortCrop", headPivot, new Vector3(0f, 0.003f, -0.003f), Quaternion.identity, new Vector3(0.985f, 0.97f, 0.985f),
                        GetMeshHairCrownMale(), mats.Hair, true);
                    break;
                }
            }
        }

        private static GameObject BuildPresetHeadgear(CharacterVisualPreset preset, Transform headPivot, CharacterMaterials mats)
        {
            if (preset == CharacterVisualPreset.LinhGirlfriend || preset == CharacterVisualPreset.ManhSales)
            {
                // Sleek Vietnamese open-face scooter half-helmet with curved visor (hidden by default; toggled when riding!)
                bool isFemale = preset == CharacterVisualPreset.LinhGirlfriend;
                Transform helmetRoot = CreateEmpty("ScooterHelmet", headPivot, new Vector3(0f, isFemale ? 0.136f : 0.148f, -0.004f));
                float scale = isFemale ? 0.93f : 1.00f;
                helmetRoot.localScale = Vector3.one * scale;

                CreateMeshPart("HelmetTopDome", helmetRoot, Vector3.zero, Quaternion.identity, Vector3.one,
                    GetMeshScooterHelmetTopDome(), mats.HelmetShell, true);
                CreateMeshPart("HelmetShell", helmetRoot, Vector3.zero, Quaternion.identity, Vector3.one,
                    GetMeshScooterHelmetShell(), mats.HelmetShell, true);
                CreateMeshPart("HelmetRimTrim", helmetRoot, new Vector3(0f, -0.022f, 0f), Quaternion.identity, Vector3.one,
                    GetMeshHelmetTrimBand(), mats.WhiteClean, false);
                CreateMeshPart("HelmetVisor", helmetRoot, new Vector3(0f, -0.014f, 0.006f), Quaternion.Euler(4f, 0f, 0f), Vector3.one,
                    GetMeshScooterHelmetVisor(), mats.HelmetVisor, false);

                helmetRoot.gameObject.SetActive(false);
                return helmetRoot.gameObject;
            }

            if (preset == CharacterVisualPreset.PoliceCsgt)
            {
                // Authentic Vietnamese CSGT Képi Cap (flared khaki crown + crimson-red band + glossy black curved peak + gold star emblem)
                Transform kepiRoot = CreateEmpty("CsgtKepiCap", headPivot, new Vector3(0f, 0.184f, 0.004f));
                kepiRoot.localRotation = Quaternion.Euler(-4f, 0f, 0f);

                CreateMeshPart("KepiCrown", kepiRoot, Vector3.zero, Quaternion.identity, Vector3.one,
                    GetMeshKepiCrown(), mats.PrimaryOutfit, true);
                CreateMeshPart("KepiRedBand", kepiRoot, new Vector3(0f, 0.002f, 0f), Quaternion.identity, Vector3.one,
                    GetMeshKepiRedBand(), mats.RedBand, false);
                CreateMeshPart("KepiVisorPeak", kepiRoot, new Vector3(0f, 0.003f, 0.015f), Quaternion.Euler(14f, 0f, 0f), Vector3.one,
                    GetMeshKepiPeak(), mats.BeltDark, true);
                CreateMeshPart("KepiGoldEmblem", kepiRoot, new Vector3(0f, 0.036f, 0.096f), Quaternion.Euler(-10f, 0f, 0f), Vector3.one,
                    GetMeshGoldStarBadge(), mats.MetalGold, false);

                return kepiRoot.gameObject;
            }

            return null;
        }

        private static GameObject BuildPresetProp(CharacterVisualPreset preset, Transform rightHandAnchor, CharacterMaterials mats)
        {
            if (rightHandAnchor == null)
            {
                return null;
            }

            if (preset == CharacterVisualPreset.LinhGirlfriend)
            {
                // Polished wooden-handle steel cooking spatula (toggled ON during morning sausage & evening dinner cooking!)
                Transform spatula = CreateEmpty("CookingSpatula", rightHandAnchor, new Vector3(0f, 0.01f, 0.02f));
                spatula.localRotation = Quaternion.Euler(12f, 0f, 0f);

                CreateMeshPart("SpatulaHandle", spatula, new Vector3(0f, 0f, 0.055f), Quaternion.Euler(90f, 0f, 0f), Vector3.one,
                    GetMeshThinRod(0.16f, 0.011f, "SpatulaHandle"), mats.WoodWarm, false);
                CreateMeshPart("SpatulaNeck", spatula, new Vector3(0f, 0f, 0.165f), Quaternion.Euler(90f, 0f, 0f), Vector3.one,
                    GetMeshThinRod(0.08f, 0.0065f, "SpatulaNeck"), mats.MetalSilver, false);
                CreateMeshPart("SpatulaBlade", spatula, new Vector3(0f, -0.004f, 0.205f), Quaternion.Euler(8f, 0f, 0f), Vector3.one,
                    GetMeshSpatulaBlade(), mats.MetalSilver, false);

                spatula.gameObject.SetActive(false);
                return spatula.gameObject;
            }

            if (preset == CharacterVisualPreset.PoliceCsgt)
            {
                // Authentic Vietnamese CSGT Red-White Striped Traffic Baton (gậy chỉ huy giao thông!)
                Transform baton = CreateEmpty("CsgtTrafficBaton", rightHandAnchor, new Vector3(0f, 0.01f, 0.02f));
                baton.localRotation = Quaternion.Euler(58f, 0f, -6f);

                CreateMeshPart("BatonGrip", baton, new Vector3(0f, 0.02f, 0f), Quaternion.identity, Vector3.one,
                    GetMeshThinRod(0.11f, 0.016f, "BatonGrip"), mats.BeltDark, false);

                // Alternating vivid crimson-red and reflective white stripes
                float[] segY = { 0.105f, 0.175f, 0.245f, 0.315f, 0.385f };
                Mesh segMesh = GetMeshThinRod(0.072f, 0.0145f, "BatonStripe");
                for (int i = 0; i < segY.Length; i++)
                {
                    Material segMat = (i % 2 == 0) ? mats.RedBand : mats.WhiteClean;
                    CreateMeshPart($"BatonSeg_{i}", baton, new Vector3(0f, segY[i], 0f), Quaternion.identity, Vector3.one, segMesh, segMat, false);
                }

                return baton.gameObject;
            }

            if (preset == CharacterVisualPreset.PhoVendor)
            {
                // Stainless-steel Phở broth ladle
                Transform ladle = CreateEmpty("PhoBrothLadle", rightHandAnchor, new Vector3(0f, 0.01f, 0.02f));
                ladle.localRotation = Quaternion.Euler(24f, 0f, 0f);

                CreateMeshPart("LadleHandle", ladle, new Vector3(0f, 0f, 0.14f), Quaternion.Euler(90f, 0f, 0f), Vector3.one,
                    GetMeshThinRod(0.28f, 0.0085f, "LadleHandle"), mats.MetalSilver, false);
                CreateMeshPart("LadleBowl", ladle, new Vector3(0f, -0.022f, 0.29f), Quaternion.identity, Vector3.one,
                    GetMeshLadleBowl(), mats.MetalSilver, false);

                return ladle.gameObject;
            }

            return null;
        }

        // ======================================================================
        // PROCEDURAL SMOOTH LOFTED & CURVED SHELL MESH LIBRARY (V2 REAL-WORLD SCALE)
        // ======================================================================

        private static Mesh GetMeshHeadMale() => GetOrCreateMesh("CharMeshV2_HeadMale", () => BuildLoftedYMesh("CharMeshV2_HeadMale", new[]
        {
            new LoftRing(0.004f, 0.001f, 0.001f, 0f, 0.015f),
            new LoftRing(0.018f, 0.042f, 0.052f, 0f, 0.016f, 0.12f), // chin
            new LoftRing(0.046f, 0.066f, 0.075f, 0f, 0.010f, 0.16f), // jawline
            new LoftRing(0.090f, 0.081f, 0.089f, 0f, 0.005f, 0.10f), // cheeks
            new LoftRing(0.128f, 0.083f, 0.092f, 0f, 0.002f, 0.08f), // eyes/temples (0.166m wide)
            new LoftRing(0.176f, 0.080f, 0.089f, 0f, -0.003f, 0.04f), // forehead
            new LoftRing(0.212f, 0.060f, 0.067f, 0f, -0.005f),       // upper crown
            new LoftRing(0.232f, 0.028f, 0.032f, 0f, -0.005f),       // top dome
            new LoftRing(0.238f, 0.001f, 0.001f, 0f, -0.005f)        // crown apex -> 1.482 + 0.238 = 1.720m
        }, 18));

        private static Mesh GetMeshHeadFemale() => GetOrCreateMesh("CharMeshV2_HeadFemale", () => BuildLoftedYMesh("CharMeshV2_HeadFemale", new[]
        {
            new LoftRing(0.004f, 0.001f, 0.001f, 0f, 0.014f),
            new LoftRing(0.016f, 0.036f, 0.045f, 0f, 0.015f, 0.06f), // soft tapered chin
            new LoftRing(0.044f, 0.060f, 0.069f, 0f, 0.008f, 0.08f), // delicate jaw
            new LoftRing(0.085f, 0.076f, 0.084f, 0f, 0.004f, 0.04f), // soft cheeks
            new LoftRing(0.120f, 0.077f, 0.086f, 0f, 0.001f, 0.04f), // eyes/temples (0.154m wide)
            new LoftRing(0.164f, 0.074f, 0.082f, 0f, -0.003f),       // forehead
            new LoftRing(0.197f, 0.055f, 0.062f, 0f, -0.005f),
            new LoftRing(0.214f, 0.025f, 0.029f, 0f, -0.005f),
            new LoftRing(0.220f, 0.001f, 0.001f, 0f, -0.005f)        // crown apex -> 1.380 + 0.220 = 1.600m
        }, 18));

        private static Mesh GetMeshNeck(bool isFemale)
        {
            string key = isFemale ? "CharMeshV2_NeckFemale" : "CharMeshV2_NeckMale";
            float rBase = isFemale ? 0.048f : 0.056f;
            float rMid = isFemale ? 0.038f : 0.046f;
            float topY = isFemale ? 0.095f : 0.118f;
            return GetOrCreateMesh(key, () => BuildLoftedYMesh(key, new[]
            {
                new LoftRing(0.000f, rBase, rBase * 0.95f),
                new LoftRing(topY * 0.28f, rMid, rMid * 0.95f),
                new LoftRing(topY * 0.80f, rMid * 0.96f, rMid * 0.94f),
                new LoftRing(topY, rMid * 0.84f, rMid * 0.84f)
            }, 12));
        }

        private static Mesh GetMeshTorsoMaleBlazer() => GetOrCreateMesh("CharMeshV2_TorsoMaleBlazer", () => BuildLoftedYMesh("CharMeshV2_TorsoMaleBlazer", new[]
        {
            new LoftRing(-0.070f, 0.002f, 0.002f),
            new LoftRing(-0.050f, 0.146f, 0.090f, 0f, 0f, 0.16f),    // blazer hem
            new LoftRing(0.030f, 0.148f, 0.094f, 0f, 0f, 0.18f),     // hips
            new LoftRing(0.160f, 0.136f, 0.086f, 0f, 0.003f, 0.20f), // tailored waist
            new LoftRing(0.320f, 0.158f, 0.096f, 0f, 0.006f, 0.22f), // slim chest
            new LoftRing(0.465f, 0.174f, 0.095f, 0f, 0.002f, 0.24f), // natural tailored shoulders (~43.5cm outer)
            new LoftRing(0.518f, 0.155f, 0.084f, 0f, 0f, 0.18f),     // shoulder slope
            new LoftRing(0.542f, 0.078f, 0.062f, 0f, 0f, 0.08f),     // collar base
            new LoftRing(0.550f, 0.002f, 0.002f)
        }, 18));

        private static Mesh GetMeshTorsoMaleShirt() => GetOrCreateMesh("CharMeshV2_TorsoMaleShirt", () => BuildLoftedYMesh("CharMeshV2_TorsoMaleShirt", new[]
        {
            new LoftRing(-0.055f, 0.002f, 0.002f),
            new LoftRing(-0.032f, 0.144f, 0.088f, 0f, 0f, 0.12f),    // pelvis
            new LoftRing(0.100f, 0.132f, 0.084f, 0f, 0.002f, 0.14f), // lean waist
            new LoftRing(0.290f, 0.152f, 0.093f, 0f, 0.006f, 0.16f), // ribcage/chest
            new LoftRing(0.455f, 0.168f, 0.092f, 0f, 0.002f, 0.18f), // natural shoulders
            new LoftRing(0.515f, 0.148f, 0.082f, 0f, 0f, 0.14f),
            new LoftRing(0.540f, 0.074f, 0.060f),
            new LoftRing(0.548f, 0.002f, 0.002f)
        }, 18));

        private static Mesh GetMeshTorsoFemaleDress() => GetOrCreateMesh("CharMeshV2_TorsoFemaleDress", () => BuildLoftedYMesh("CharMeshV2_TorsoFemaleDress", new[]
        {
            new LoftRing(-0.050f, 0.002f, 0.002f),
            new LoftRing(-0.026f, 0.134f, 0.088f, 0f, -0.004f, 0.06f), // graceful hips
            new LoftRing(0.110f, 0.102f, 0.074f, 0f, 0.002f, 0.06f),   // slender waist
            new LoftRing(0.245f, 0.126f, 0.090f, 0f, 0.010f, 0.08f),   // bust contour
            new LoftRing(0.365f, 0.136f, 0.084f, 0f, 0.004f, 0.10f),   // upper chest
            new LoftRing(0.460f, 0.146f, 0.076f, 0f, 0f, 0.10f),       // graceful shoulders (~37cm outer)
            new LoftRing(0.494f, 0.068f, 0.056f),
            new LoftRing(0.502f, 0.002f, 0.002f)
        }, 18));

        private static Mesh GetMeshSkirtALine() => GetOrCreateMesh("CharMeshV2_SkirtALine", () => BuildCurvedArcShellMesh("CharMeshV2_SkirtALine", new[]
        {
            new ArcRing(-0.420f, 0.195f, 0.168f, -0.004f), // flared A-line knee hem (double-sided solid)
            new ArcRing(-0.280f, 0.172f, 0.144f, -0.003f),
            new ArcRing(-0.140f, 0.144f, 0.114f, -0.002f),
            new ArcRing(0.010f, 0.108f, 0.080f, 0.002f)    // slender waist join
        }, 0f, 360f, 18, 0.011f));

        private static Mesh GetMeshLinhCardiganShell() => GetOrCreateMesh("CharMeshV2_LinhCardiganShell", () => BuildCurvedArcShellMesh("CharMeshV2_LinhCardiganShell", new[]
        {
            new ArcRing(0.000f, 0.142f, 0.099f, -0.004f),
            new ArcRing(0.110f, 0.112f, 0.085f, 0.001f),
            new ArcRing(0.250f, 0.136f, 0.101f, 0.008f),
            new ArcRing(0.395f, 0.148f, 0.092f, 0.003f),
            new ArcRing(0.465f, 0.150f, 0.083f, 0f)
        }, 28f, 332f, 16, 0.012f));

        private static Mesh GetMeshAoDaiPanelFront() => GetOrCreateMesh("CharMeshV2_AoDaiPanelFront", () => BuildCurvedArcShellMesh("CharMeshV2_AoDaiPanelFront", new[]
        {
            new ArcRing(-0.560f, 0.172f, 0.128f, 0.012f),
            new ArcRing(-0.340f, 0.154f, 0.116f, 0.008f),
            new ArcRing(-0.140f, 0.136f, 0.102f, 0.005f),
            new ArcRing(0.015f, 0.110f, 0.084f, 0.003f)
        }, -42f, 42f, 10, 0.009f));

        private static Mesh GetMeshAoDaiPanelBack() => GetOrCreateMesh("CharMeshV2_AoDaiPanelBack", () => BuildCurvedArcShellMesh("CharMeshV2_AoDaiPanelBack", new[]
        {
            new ArcRing(-0.560f, 0.172f, 0.134f, -0.012f),
            new ArcRing(-0.340f, 0.154f, 0.120f, -0.008f),
            new ArcRing(-0.140f, 0.136f, 0.104f, -0.005f),
            new ArcRing(0.015f, 0.110f, 0.086f, -0.003f)
        }, 138f, 222f, 10, 0.009f));

        private static Mesh GetMeshApron(bool isFemale)
        {
            string key = isFemale ? "CharMeshV2_ApronFemale" : "CharMeshV2_ApronMale";
            float w = isFemale ? 0.134f : 0.156f;
            float d = isFemale ? 0.098f : 0.103f;
            return GetOrCreateMesh(key, () => BuildCurvedArcShellMesh(key, new[]
            {
                new ArcRing(-0.240f, w * 1.06f, d * 1.06f, 0.004f),
                new ArcRing(-0.040f, w * 0.98f, d * 1.02f, 0.004f),
                new ArcRing(0.110f, w * 0.90f, d * 0.96f, 0.005f),
                new ArcRing(0.280f, w * 0.88f, d * 0.99f, 0.007f),
                new ArcRing(0.415f, w * 0.72f, d * 0.91f, 0.005f)
            }, -58f, 58f, 12, 0.009f));
        }

        private static Mesh GetMeshApronPocket() => GetOrCreateMesh("CharMeshV2_ApronPocket", () => BuildLoftedZMesh("CharMeshV2_ApronPocket", new[]
        {
            new LoftRing(-0.005f, 0.060f, 0.044f, 0f, 0f, 0.35f),
            new LoftRing(0.004f, 0.056f, 0.040f, 0f, 0f, 0.35f),
            new LoftRing(0.009f, 0.002f, 0.002f)
        }, 12));

        private static Mesh GetMeshShirtFrontInsert() => GetOrCreateMesh("CharMeshV2_ShirtFrontInsert", () => BuildLoftedYMesh("CharMeshV2_ShirtFrontInsert", new[]
        {
            new LoftRing(-0.095f, 0.002f, 0.002f),
            new LoftRing(-0.038f, 0.022f, 0.050f),
            new LoftRing(0.108f, 0.050f, 0.056f),
            new LoftRing(0.210f, 0.062f, 0.048f),
            new LoftRing(0.228f, 0.002f, 0.002f)
        }, 10));

        private static Mesh GetMeshShirtCollar(bool isFemale)
        {
            string key = isFemale ? "CharMeshV2_CollarFemale" : "CharMeshV2_CollarMale";
            float rx = isFemale ? 0.062f : 0.072f;
            float rz = isFemale ? 0.058f : 0.068f;
            return GetOrCreateMesh(key, () => BuildCurvedArcShellMesh(key, new[]
            {
                new ArcRing(-0.009f, rx * 1.08f, rz * 1.08f),
                new ArcRing(0.020f, rx, rz),
                new ArcRing(0.040f, rx * 0.92f, rz * 0.92f)
            }, 26f, 334f, 14, 0.008f));
        }

        private static Mesh GetMeshMandarinCollar() => GetOrCreateMesh("CharMeshV2_MandarinCollar", () => BuildCurvedArcShellMesh("CharMeshV2_MandarinCollar", new[]
        {
            new ArcRing(0.000f, 0.060f, 0.056f),
            new ArcRing(0.024f, 0.052f, 0.050f),
            new ArcRing(0.046f, 0.050f, 0.048f)
        }, 10f, 350f, 14, 0.007f));

        private static Mesh GetMeshBlazerLapel() => GetOrCreateMesh("CharMeshV2_BlazerLapel", () => BuildLoftedYMesh("CharMeshV2_BlazerLapel", new[]
        {
            new LoftRing(-0.140f, 0.002f, 0.002f),
            new LoftRing(-0.110f, 0.014f, 0.010f, 0f, 0f, 0.30f),
            new LoftRing(0.018f, 0.027f, 0.012f, 0f, 0f, 0.30f),
            new LoftRing(0.110f, 0.022f, 0.011f, 0f, 0f, 0.25f),
            new LoftRing(0.138f, 0.002f, 0.002f)
        }, 10));

        private static Mesh GetMeshTieKnot() => GetOrCreateMesh("CharMeshV2_TieKnot", () => BuildLoftedYMesh("CharMeshV2_TieKnot", new[]
        {
            new LoftRing(-0.020f, 0.002f, 0.002f),
            new LoftRing(-0.012f, 0.014f, 0.011f, 0f, 0f, 0.25f),
            new LoftRing(0.012f, 0.019f, 0.014f, 0f, 0f, 0.25f),
            new LoftRing(0.020f, 0.002f, 0.002f)
        }, 10));

        private static Mesh GetMeshTieBlade() => GetOrCreateMesh("CharMeshV2_TieBlade", () => BuildLoftedYMesh("CharMeshV2_TieBlade", new[]
        {
            new LoftRing(-0.145f, 0.002f, 0.002f),
            new LoftRing(-0.114f, 0.024f, 0.008f, 0f, 0f, 0.25f),
            new LoftRing(0.018f, 0.018f, 0.008f, 0f, 0f, 0.20f),
            new LoftRing(0.122f, 0.012f, 0.007f),
            new LoftRing(0.134f, 0.002f, 0.002f)
        }, 10));

        private static Mesh GetMeshPoloPlacket() => GetOrCreateMesh("CharMeshV2_PoloPlacket", () => BuildLoftedYMesh("CharMeshV2_PoloPlacket", new[]
        {
            new LoftRing(-0.075f, 0.002f, 0.002f),
            new LoftRing(-0.065f, 0.014f, 0.007f, 0f, 0f, 0.32f),
            new LoftRing(0.065f, 0.014f, 0.007f, 0f, 0f, 0.32f),
            new LoftRing(0.075f, 0.002f, 0.002f)
        }, 10));

        private static Mesh GetMeshCoachWhistle() => GetOrCreateMesh("CharMeshV2_CoachWhistle", () => BuildLoftedZMesh("CharMeshV2_CoachWhistle", new[]
        {
            new LoftRing(-0.022f, 0.002f, 0.002f),
            new LoftRing(-0.016f, 0.011f, 0.011f),
            new LoftRing(0.004f, 0.012f, 0.012f),
            new LoftRing(0.020f, 0.007f, 0.006f, 0f, 0.003f, 0.25f),
            new LoftRing(0.026f, 0.002f, 0.002f, 0f, 0.003f)
        }, 10));

        private static Mesh GetMeshStopwatch() => GetOrCreateMesh("CharMeshV2_Stopwatch", () => BuildLoftedZMesh("CharMeshV2_Stopwatch", new[]
        {
            new LoftRing(-0.006f, 0.018f, 0.018f),
            new LoftRing(0.005f, 0.017f, 0.017f),
            new LoftRing(0.009f, 0.002f, 0.002f)
        }, 12));

        private static Mesh GetMeshBeltBand(bool isFemale)
        {
            string key = isFemale ? "CharMeshV2_BeltFemale" : "CharMeshV2_BeltMale";
            float rx = isFemale ? 0.108f : 0.144f;
            float rz = isFemale ? 0.080f : 0.092f;
            float halfH = isFemale ? 0.013f : 0.018f;
            return GetOrCreateMesh(key, () => BuildLoftedYMesh(key, new[]
            {
                new LoftRing(-halfH, rx, rz, 0f, 0.002f, 0.16f),
                new LoftRing(0f, rx * 1.02f, rz * 1.02f, 0f, 0.002f, 0.16f),
                new LoftRing(halfH, rx, rz, 0f, 0.002f, 0.16f)
            }, 16));
        }

        private static Mesh GetMeshBuckle() => GetOrCreateMesh("CharMeshV2_BeltBuckle", () => BuildLoftedZMesh("CharMeshV2_BeltBuckle", new[]
        {
            new LoftRing(-0.007f, 0.022f, 0.019f, 0f, 0f, 0.35f),
            new LoftRing(0.007f, 0.020f, 0.017f, 0f, 0f, 0.35f),
            new LoftRing(0.010f, 0.002f, 0.002f)
        }, 10));

        private static Mesh GetMeshCollarTab() => GetOrCreateMesh("CharMeshV2_CollarTab", () => BuildLoftedZMesh("CharMeshV2_CollarTab", new[]
        {
            new LoftRing(-0.004f, 0.017f, 0.010f, 0f, 0f, 0.35f),
            new LoftRing(0.004f, 0.016f, 0.009f, 0f, 0f, 0.35f),
            new LoftRing(0.007f, 0.002f, 0.002f)
        }, 8));

        private static Mesh GetMeshEpaulette() => GetOrCreateMesh("CharMeshV2_Epaulette", () => BuildLoftedYMesh("CharMeshV2_Epaulette", new[]
        {
            new LoftRing(-0.004f, 0.042f, 0.018f, 0f, 0f, 0.30f),
            new LoftRing(0.007f, 0.039f, 0.017f, 0f, 0f, 0.30f),
            new LoftRing(0.010f, 0.002f, 0.002f)
        }, 10));

        private static Mesh GetMeshSmallBadge() => GetOrCreateMesh("CharMeshV2_SmallBadge", () => BuildLoftedZMesh("CharMeshV2_SmallBadge", new[]
        {
            new LoftRing(-0.0035f, 0.014f, 0.014f),
            new LoftRing(0.0035f, 0.013f, 0.013f),
            new LoftRing(0.007f, 0.002f, 0.002f)
        }, 10));

        private static Mesh GetMeshIdCard() => GetOrCreateMesh("CharMeshV2_IdCard", () => BuildLoftedZMesh("CharMeshV2_IdCard", new[]
        {
            new LoftRing(-0.0035f, 0.023f, 0.034f, 0f, 0f, 0.38f),
            new LoftRing(0.0035f, 0.022f, 0.033f, 0f, 0f, 0.38f),
            new LoftRing(0.006f, 0.002f, 0.002f)
        }, 10));

        // Limbs (real-world Vietnamese adult tapered proportions with rounded joint caps)
        private static Mesh GetMeshUpperArmMale() => GetOrCreateMesh("CharMeshV2_UpperArmMale", () => BuildLoftedYMesh("CharMeshV2_UpperArmMale", new[]
        {
            new LoftRing(-0.308f, 0.002f, 0.002f),
            new LoftRing(-0.292f, 0.038f, 0.038f),
            new LoftRing(-0.158f, 0.044f, 0.044f),
            new LoftRing(-0.016f, 0.047f, 0.046f),
            new LoftRing(0.024f, 0.042f, 0.040f),
            new LoftRing(0.040f, 0.002f, 0.002f)
        }, 14));

        private static Mesh GetMeshUpperArmFemale() => GetOrCreateMesh("CharMeshV2_UpperArmFemale", () => BuildLoftedYMesh("CharMeshV2_UpperArmFemale", new[]
        {
            new LoftRing(-0.282f, 0.002f, 0.002f),
            new LoftRing(-0.268f, 0.031f, 0.031f),
            new LoftRing(-0.142f, 0.036f, 0.036f),
            new LoftRing(-0.012f, 0.038f, 0.037f),
            new LoftRing(0.020f, 0.033f, 0.032f),
            new LoftRing(0.034f, 0.002f, 0.002f)
        }, 14));

        private static Mesh GetMeshShortSleeveMale() => GetOrCreateMesh("CharMeshV2_ShortSleeveMale", () => BuildLoftedYMesh("CharMeshV2_ShortSleeveMale", new[]
        {
            new LoftRing(-0.165f, 0.048f, 0.048f),
            new LoftRing(-0.095f, 0.051f, 0.050f),
            new LoftRing(-0.012f, 0.053f, 0.051f),
            new LoftRing(0.028f, 0.045f, 0.044f),
            new LoftRing(0.044f, 0.002f, 0.002f)
        }, 14));

        private static Mesh GetMeshShortSleeveFemale() => GetOrCreateMesh("CharMeshV2_ShortSleeveFemale", () => BuildLoftedYMesh("CharMeshV2_ShortSleeveFemale", new[]
        {
            new LoftRing(-0.148f, 0.040f, 0.040f),
            new LoftRing(-0.082f, 0.042f, 0.042f),
            new LoftRing(-0.008f, 0.044f, 0.043f),
            new LoftRing(0.024f, 0.037f, 0.036f),
            new LoftRing(0.038f, 0.002f, 0.002f)
        }, 14));

        private static Mesh GetMeshForearmMale() => GetOrCreateMesh("CharMeshV2_ForearmMale", () => BuildLoftedYMesh("CharMeshV2_ForearmMale", new[]
        {
            new LoftRing(-0.270f, 0.002f, 0.002f),
            new LoftRing(-0.258f, 0.029f, 0.028f),
            new LoftRing(-0.135f, 0.035f, 0.034f),
            new LoftRing(-0.012f, 0.038f, 0.037f),
            new LoftRing(0.018f, 0.031f, 0.031f),
            new LoftRing(0.030f, 0.002f, 0.002f)
        }, 14));

        private static Mesh GetMeshForearmFemale() => GetOrCreateMesh("CharMeshV2_ForearmFemale", () => BuildLoftedYMesh("CharMeshV2_ForearmFemale", new[]
        {
            new LoftRing(-0.248f, 0.002f, 0.002f),
            new LoftRing(-0.235f, 0.024f, 0.023f),
            new LoftRing(-0.122f, 0.029f, 0.028f),
            new LoftRing(-0.010f, 0.031f, 0.030f),
            new LoftRing(0.016f, 0.026f, 0.026f),
            new LoftRing(0.026f, 0.002f, 0.002f)
        }, 14));

        private static Mesh GetMeshWristCuff() => GetOrCreateMesh("CharMeshV2_WristCuff", () => BuildLoftedYMesh("CharMeshV2_WristCuff", new[]
        {
            new LoftRing(-0.020f, 0.031f, 0.029f),
            new LoftRing(0.016f, 0.032f, 0.030f)
        }, 12));

        private static Mesh GetMeshWatchBand() => GetOrCreateMesh("CharMeshV2_WatchBand", () => BuildLoftedYMesh("CharMeshV2_WatchBand", new[]
        {
            new LoftRing(-0.009f, 0.032f, 0.030f),
            new LoftRing(0.009f, 0.032f, 0.030f)
        }, 12));

        private static Mesh GetMeshWatchDial() => GetOrCreateMesh("CharMeshV2_WatchDial", () => BuildLoftedZMesh("CharMeshV2_WatchDial", new[]
        {
            new LoftRing(-0.0035f, 0.013f, 0.013f),
            new LoftRing(0.0045f, 0.012f, 0.012f),
            new LoftRing(0.007f, 0.002f, 0.002f)
        }, 12));

        private static Mesh GetMeshHandMale() => GetOrCreateMesh("CharMeshV2_HandMale", () => BuildLoftedYMesh("CharMeshV2_HandMale", new[]
        {
            new LoftRing(-0.115f, 0.002f, 0.002f, 0f, 0.005f),
            new LoftRing(-0.092f, 0.024f, 0.014f, 0f, 0.005f, 0.14f),
            new LoftRing(-0.042f, 0.032f, 0.019f, 0f, 0.003f, 0.16f),
            new LoftRing(0.002f, 0.027f, 0.021f),
            new LoftRing(0.014f, 0.002f, 0.002f)
        }, 12));

        private static Mesh GetMeshHandFemale() => GetOrCreateMesh("CharMeshV2_HandFemale", () => BuildLoftedYMesh("CharMeshV2_HandFemale", new[]
        {
            new LoftRing(-0.100f, 0.002f, 0.002f, 0f, 0.004f),
            new LoftRing(-0.080f, 0.020f, 0.012f, 0f, 0.004f, 0.10f),
            new LoftRing(-0.036f, 0.027f, 0.016f, 0f, 0.002f, 0.12f),
            new LoftRing(0.002f, 0.023f, 0.018f),
            new LoftRing(0.012f, 0.002f, 0.002f)
        }, 12));

        private static Mesh GetMeshThighMale() => GetOrCreateMesh("CharMeshV2_ThighMale", () => BuildLoftedYMesh("CharMeshV2_ThighMale", new[]
        {
            new LoftRing(-0.448f, 0.002f, 0.002f),
            new LoftRing(-0.425f, 0.050f, 0.052f),
            new LoftRing(-0.228f, 0.062f, 0.065f),
            new LoftRing(-0.020f, 0.070f, 0.074f), // lean tailored trouser thigh
            new LoftRing(0.038f, 0.060f, 0.062f),
            new LoftRing(0.060f, 0.002f, 0.002f)
        }, 14));

        private static Mesh GetMeshShinMale() => GetOrCreateMesh("CharMeshV2_ShinMale", () => BuildLoftedYMesh("CharMeshV2_ShinMale", new[]
        {
            new LoftRing(-0.432f, 0.002f, 0.002f),
            new LoftRing(-0.415f, 0.039f, 0.041f), // tailored ankle hem
            new LoftRing(-0.225f, 0.047f, 0.049f, 0f, -0.004f), // lean calf
            new LoftRing(-0.042f, 0.050f, 0.052f),
            new LoftRing(0.020f, 0.045f, 0.046f),
            new LoftRing(0.038f, 0.002f, 0.002f)
        }, 14));

        private static Mesh GetMeshThighFemale() => GetOrCreateMesh("CharMeshV2_ThighFemale", () => BuildLoftedYMesh("CharMeshV2_ThighFemale", new[]
        {
            new LoftRing(-0.418f, 0.002f, 0.002f),
            new LoftRing(-0.398f, 0.040f, 0.041f),
            new LoftRing(-0.210f, 0.049f, 0.051f),
            new LoftRing(-0.015f, 0.058f, 0.060f),
            new LoftRing(0.032f, 0.049f, 0.051f),
            new LoftRing(0.052f, 0.002f, 0.002f)
        }, 14));

        private static Mesh GetMeshShinFemale() => GetOrCreateMesh("CharMeshV2_ShinFemale", () => BuildLoftedYMesh("CharMeshV2_ShinFemale", new[]
        {
            new LoftRing(-0.408f, 0.002f, 0.002f),
            new LoftRing(-0.394f, 0.029f, 0.030f), // graceful ankle
            new LoftRing(-0.200f, 0.038f, 0.040f, 0f, -0.004f), // smooth calf
            new LoftRing(-0.036f, 0.040f, 0.041f),
            new LoftRing(0.018f, 0.036f, 0.037f),
            new LoftRing(0.036f, 0.002f, 0.002f)
        }, 14));

        private static Mesh GetMeshAoDaiThigh() => GetOrCreateMesh("CharMeshV2_AoDaiThigh", () => BuildLoftedYMesh("CharMeshV2_AoDaiThigh", new[]
        {
            new LoftRing(-0.418f, 0.002f, 0.002f),
            new LoftRing(-0.398f, 0.060f, 0.063f),
            new LoftRing(-0.205f, 0.063f, 0.065f),
            new LoftRing(-0.015f, 0.064f, 0.066f),
            new LoftRing(0.034f, 0.054f, 0.056f),
            new LoftRing(0.052f, 0.002f, 0.002f)
        }, 14));

        private static Mesh GetMeshAoDaiShin() => GetOrCreateMesh("CharMeshV2_AoDaiShin", () => BuildLoftedYMesh("CharMeshV2_AoDaiShin", new[]
        {
            new LoftRing(-0.405f, 0.002f, 0.002f),
            new LoftRing(-0.390f, 0.066f, 0.070f), // flowing wide silk trouser hem
            new LoftRing(-0.195f, 0.061f, 0.064f),
            new LoftRing(-0.020f, 0.058f, 0.060f),
            new LoftRing(0.020f, 0.050f, 0.052f),
            new LoftRing(0.036f, 0.002f, 0.002f)
        }, 14));

        // Sculpted smooth rounded shoes (lofted along +Z from heel to rounded toebox)
        private static Mesh GetMeshShoeSneaker() => GetOrCreateMesh("CharMeshV2_ShoeSneaker", () => BuildLoftedZMesh("CharMeshV2_ShoeSneaker", new[]
        {
            new LoftRing(-0.074f, 0.002f, 0.002f, 0f, 0.003f),
            new LoftRing(-0.058f, 0.041f, 0.032f, 0f, 0.006f, 0.14f), // heel counter (bottom -0.026)
            new LoftRing(-0.012f, 0.045f, 0.034f, 0f, 0.008f, 0.16f), // instep/tongue
            new LoftRing(0.046f, 0.045f, 0.027f, 0f, 0.001f, 0.14f),  // vamp
            new LoftRing(0.100f, 0.036f, 0.019f, 0f, -0.005f, 0.10f), // rounded toebox
            new LoftRing(0.120f, 0.002f, 0.002f, 0f, -0.006f)
        }, 14));

        private static Mesh GetMeshShoeSneakerFemale() => GetOrCreateMesh("CharMeshV2_ShoeSneakerFemale", () => BuildLoftedZMesh("CharMeshV2_ShoeSneakerFemale", new[]
        {
            new LoftRing(-0.066f, 0.002f, 0.002f, 0f, 0.003f),
            new LoftRing(-0.052f, 0.036f, 0.029f, 0f, 0.004f, 0.12f),
            new LoftRing(-0.010f, 0.040f, 0.031f, 0f, 0.006f, 0.14f),
            new LoftRing(0.042f, 0.040f, 0.025f, 0f, 0.000f, 0.12f),
            new LoftRing(0.088f, 0.032f, 0.018f, 0f, -0.005f, 0.08f),
            new LoftRing(0.106f, 0.002f, 0.002f, 0f, -0.006f)
        }, 14));

        private static Mesh GetMeshShoeDress() => GetOrCreateMesh("CharMeshV2_ShoeDress", () => BuildLoftedZMesh("CharMeshV2_ShoeDress", new[]
        {
            new LoftRing(-0.072f, 0.002f, 0.002f, 0f, 0.002f),
            new LoftRing(-0.056f, 0.038f, 0.031f, 0f, 0.005f, 0.12f),
            new LoftRing(-0.010f, 0.042f, 0.033f, 0f, 0.007f, 0.12f),
            new LoftRing(0.050f, 0.040f, 0.024f, 0f, 0.000f, 0.10f),
            new LoftRing(0.108f, 0.029f, 0.017f, 0f, -0.005f, 0.08f),
            new LoftRing(0.126f, 0.002f, 0.002f, 0f, -0.006f)
        }, 14));

        private static Mesh GetMeshShoeFlat() => GetOrCreateMesh("CharMeshV2_ShoeFlat", () => BuildLoftedZMesh("CharMeshV2_ShoeFlat", new[]
        {
            new LoftRing(-0.062f, 0.002f, 0.002f, 0f, 0.000f),
            new LoftRing(-0.048f, 0.033f, 0.023f, 0f, 0.002f, 0.08f),
            new LoftRing(-0.008f, 0.036f, 0.022f, 0f, 0.002f, 0.08f),
            new LoftRing(0.044f, 0.035f, 0.018f, 0f, -0.002f, 0.06f),
            new LoftRing(0.088f, 0.027f, 0.014f, 0f, -0.005f, 0.04f),
            new LoftRing(0.102f, 0.002f, 0.002f, 0f, -0.006f)
        }, 14));

        private static Mesh GetMeshShoeSole(bool isFlat)
        {
            string key = isFlat ? "CharMeshV2_SoleFlat" : "CharMeshV2_SoleStandard";
            float s = isFlat ? 0.84f : 0.96f;
            float halfThick = isFlat ? 0.009f : 0.011f;
            return GetOrCreateMesh(key, () => BuildLoftedZMesh(key, new[]
            {
                new LoftRing(-0.072f * s, 0.002f, 0.002f),
                new LoftRing(-0.056f * s, 0.042f * s, halfThick, 0f, 0f, 0.16f),
                new LoftRing(0.044f * s, 0.047f * s, halfThick, 0f, 0f, 0.16f),
                new LoftRing(0.102f * s, 0.036f * s, halfThick * 0.92f, 0f, 0f, 0.12f),
                new LoftRing(0.120f * s, 0.002f, 0.002f)
            }, 12));
        }

        // Facial micro-meshes (proportioned cleanly for 0.166m male / 0.154m female head)
        private static Mesh GetMeshEar() => GetOrCreateMesh("CharMeshV2_Ear", () => BuildLoftedYMesh("CharMeshV2_Ear", new[]
        {
            new LoftRing(-0.020f, 0.001f, 0.001f),
            new LoftRing(-0.012f, 0.0095f, 0.0125f),
            new LoftRing(0.005f, 0.0120f, 0.0165f),
            new LoftRing(0.020f, 0.0090f, 0.0125f),
            new LoftRing(0.025f, 0.001f, 0.001f)
        }, 10));

        private static Mesh GetMeshNose(bool isFemale)
        {
            string key = isFemale ? "CharMeshV2_NoseFemale" : "CharMeshV2_NoseMale";
            float sx = isFemale ? 0.0092f : 0.0112f;
            float sz = isFemale ? 0.0102f : 0.0126f;
            return GetOrCreateMesh(key, () => BuildLoftedYMesh(key, new[]
            {
                new LoftRing(-0.012f, 0.001f, 0.001f),
                new LoftRing(-0.005f, sx, sz),
                new LoftRing(0.010f, sx * 0.72f, sz * 0.65f, 0f, -0.0025f),
                new LoftRing(0.020f, 0.001f, 0.001f, 0f, -0.0042f)
            }, 10));
        }

        private static Mesh GetMeshEyeSclera(bool isFemale)
        {
            string key = isFemale ? "CharMeshV2_EyeWhiteF" : "CharMeshV2_EyeWhiteM";
            float rx = isFemale ? 0.0148f : 0.0134f;
            float ry = isFemale ? 0.0115f : 0.0098f;
            return GetOrCreateMesh(key, () => BuildLoftedYMesh(key, new[]
            {
                new LoftRing(-ry, 0.001f, 0.001f),
                new LoftRing(-ry * 0.45f, rx * 0.85f, 0.0075f),
                new LoftRing(0f, rx, 0.0090f),
                new LoftRing(ry * 0.45f, rx * 0.85f, 0.0075f),
                new LoftRing(ry, 0.001f, 0.001f)
            }, 12));
        }

        private static Mesh GetMeshEyeIris(bool isFemale)
        {
            string key = isFemale ? "CharMeshV2_EyeIrisF" : "CharMeshV2_EyeIrisM";
            float r = isFemale ? 0.0090f : 0.0078f;
            return GetOrCreateMesh(key, () => BuildLoftedYMesh(key, new[]
            {
                new LoftRing(-r * 1.05f, 0.001f, 0.001f),
                new LoftRing(-r * 0.45f, r * 0.88f, 0.0068f),
                new LoftRing(0f, r, 0.0076f),
                new LoftRing(r * 0.45f, r * 0.88f, 0.0068f),
                new LoftRing(r * 1.05f, 0.001f, 0.001f)
            }, 12));
        }

        private static Mesh GetMeshEyeCatchlight() => GetOrCreateMesh("CharMeshV2_EyeCatchlight", () => BuildLoftedYMesh("CharMeshV2_EyeCatchlight", new[]
        {
            new LoftRing(-0.0026f, 0.0005f, 0.0005f),
            new LoftRing(0f, 0.0026f, 0.0026f),
            new LoftRing(0.0026f, 0.0005f, 0.0005f)
        }, 8));

        private static Mesh GetMeshEyebrow(bool isFemale)
        {
            string key = isFemale ? "CharMeshV2_EyebrowF" : "CharMeshV2_EyebrowM";
            float w = isFemale ? 0.018f : 0.020f;
            float h = isFemale ? 0.0030f : 0.0042f;
            return GetOrCreateMesh(key, () => BuildLoftedYMesh(key, new[]
            {
                new LoftRing(-h, 0.001f, 0.001f),
                new LoftRing(0f, w, 0.0050f, 0f, 0f, 0.12f),
                new LoftRing(h, 0.001f, 0.001f)
            }, 10));
        }

        private static Mesh GetMeshMouth(bool isFemale)
        {
            string key = isFemale ? "CharMeshV2_MouthF" : "CharMeshV2_MouthM";
            float w = isFemale ? 0.0175f : 0.0195f;
            float h = isFemale ? 0.0054f : 0.0042f;
            return GetOrCreateMesh(key, () => BuildLoftedYMesh(key, new[]
            {
                new LoftRing(-h, 0.001f, 0.001f),
                new LoftRing(0f, w, 0.0065f),
                new LoftRing(h, 0.001f, 0.001f)
            }, 10));
        }

        private static Mesh GetMeshBlushOval() => GetOrCreateMesh("CharMeshV2_BlushOval", () => BuildLoftedYMesh("CharMeshV2_BlushOval", new[]
        {
            new LoftRing(-0.009f, 0.001f, 0.001f),
            new LoftRing(0f, 0.0145f, 0.0042f),
            new LoftRing(0.009f, 0.001f, 0.001f)
        }, 10));

        // Hair meshes (full 360° upper crown domes + wrap-around back/side shells fitted cleanly to V2 head)
        private static Mesh GetMeshHairTopDomeMale() => GetOrCreateMesh("CharMeshV2_HairTopDomeMale", () => BuildLoftedYMesh("CharMeshV2_HairTopDomeMale", new[]
        {
            new LoftRing(0.156f, 0.085f, 0.094f, 0f, -0.005f),
            new LoftRing(0.184f, 0.088f, 0.097f, 0f, -0.004f),
            new LoftRing(0.216f, 0.073f, 0.081f, 0f, -0.004f),
            new LoftRing(0.240f, 0.042f, 0.047f, 0f, -0.004f),
            new LoftRing(0.250f, 0.002f, 0.002f, 0f, -0.004f)
        }, 18));

        private static Mesh GetMeshHairTopDomeFemale() => GetOrCreateMesh("CharMeshV2_HairTopDomeFemale", () => BuildLoftedYMesh("CharMeshV2_HairTopDomeFemale", new[]
        {
            new LoftRing(0.148f, 0.080f, 0.088f, 0f, -0.004f),
            new LoftRing(0.174f, 0.083f, 0.092f, 0f, -0.004f),
            new LoftRing(0.204f, 0.068f, 0.076f, 0f, -0.004f),
            new LoftRing(0.224f, 0.037f, 0.042f, 0f, -0.004f),
            new LoftRing(0.233f, 0.002f, 0.002f, 0f, -0.004f)
        }, 18));

        private static Mesh GetMeshHairCrownMale() => GetOrCreateMesh("CharMeshV2_HairCrownMale", () => BuildCurvedArcShellMesh("CharMeshV2_HairCrownMale", new[]
        {
            new ArcRing(0.080f, 0.085f, 0.094f, -0.005f),
            new ArcRing(0.124f, 0.089f, 0.098f, -0.004f),
            new ArcRing(0.176f, 0.088f, 0.097f, -0.003f),
            new ArcRing(0.204f, 0.078f, 0.086f, -0.004f)
        }, 58f, 302f, 16, 0.012f));

        private static Mesh GetMeshMaleHairCrest() => GetOrCreateMesh("CharMeshV2_MaleHairCrest", () => BuildLoftedZMesh("CharMeshV2_MaleHairCrest", new[]
        {
            new LoftRing(-0.080f, 0.002f, 0.002f),
            new LoftRing(-0.048f, 0.062f, 0.028f, 0f, 0.003f),
            new LoftRing(0.004f, 0.070f, 0.032f, 0f, 0.005f),
            new LoftRing(0.048f, 0.058f, 0.025f, 0f, 0.000f),
            new LoftRing(0.070f, 0.002f, 0.002f, 0f, -0.006f)
        }, 14));

        private static Mesh GetMeshHairCrownFemale() => GetOrCreateMesh("CharMeshV2_HairCrownFemale", () => BuildCurvedArcShellMesh("CharMeshV2_HairCrownFemale", new[]
        {
            new ArcRing(0.072f, 0.082f, 0.090f, -0.005f),
            new ArcRing(0.118f, 0.085f, 0.094f, -0.004f),
            new ArcRing(0.168f, 0.083f, 0.092f, -0.003f),
            new ArcRing(0.194f, 0.073f, 0.081f, -0.004f)
        }, 54f, 306f, 16, 0.012f));

        private static Mesh GetMeshHairBangSweep() => GetOrCreateMesh("CharMeshV2_HairBangSweep", () => BuildLoftedZMesh("CharMeshV2_HairBangSweep", new[]
        {
            new LoftRing(-0.045f, 0.002f, 0.002f),
            new LoftRing(-0.020f, 0.045f, 0.022f),
            new LoftRing(0.015f, 0.051f, 0.019f, 0f, -0.005f),
            new LoftRing(0.041f, 0.031f, 0.011f, 0f, -0.014f),
            new LoftRing(0.053f, 0.002f, 0.002f, 0f, -0.019f)
        }, 12));

        private static Mesh GetMeshHairSideLock() => GetOrCreateMesh("CharMeshV2_HairSideLock", () => BuildLoftedYMesh("CharMeshV2_HairSideLock", new[]
        {
            new LoftRing(-0.155f, 0.002f, 0.002f, 0f, -0.012f),
            new LoftRing(-0.112f, 0.019f, 0.026f, 0f, -0.008f),
            new LoftRing(-0.032f, 0.026f, 0.034f, 0f, -0.003f),
            new LoftRing(0.038f, 0.027f, 0.035f),
            new LoftRing(0.068f, 0.002f, 0.002f)
        }, 12));

        private static Mesh GetMeshHairBackFlow() => GetOrCreateMesh("CharMeshV2_HairBackFlow", () => BuildLoftedYMesh("CharMeshV2_HairBackFlow", new[]
        {
            new LoftRing(-0.215f, 0.002f, 0.002f, 0f, -0.026f),
            new LoftRing(-0.182f, 0.096f, 0.044f, 0f, -0.023f),
            new LoftRing(-0.090f, 0.102f, 0.055f, 0f, -0.015f),
            new LoftRing(0.012f, 0.092f, 0.058f, 0f, -0.005f),
            new LoftRing(0.072f, 0.072f, 0.048f),
            new LoftRing(0.095f, 0.002f, 0.002f)
        }, 14));

        private static Mesh GetMeshHairPonytail() => GetOrCreateMesh("CharMeshV2_HairPonytail", () => BuildLoftedYMesh("CharMeshV2_HairPonytail", new[]
        {
            new LoftRing(-0.165f, 0.002f, 0.002f, 0f, -0.028f),
            new LoftRing(-0.122f, 0.026f, 0.028f, 0f, -0.022f),
            new LoftRing(-0.054f, 0.042f, 0.044f, 0f, -0.014f),
            new LoftRing(0.000f, 0.031f, 0.033f, 0f, -0.004f),
            new LoftRing(0.022f, 0.002f, 0.002f)
        }, 12));

        private static Mesh GetMeshHairBun() => GetOrCreateMesh("CharMeshV2_HairBun", () => BuildLoftedYMesh("CharMeshV2_HairBun", new[]
        {
            new LoftRing(-0.046f, 0.002f, 0.002f),
            new LoftRing(-0.030f, 0.039f, 0.036f),
            new LoftRing(0.000f, 0.047f, 0.042f),
            new LoftRing(0.030f, 0.039f, 0.036f),
            new LoftRing(0.046f, 0.002f, 0.002f)
        }, 14));

        private static Mesh GetMeshHairScrunchie() => GetOrCreateMesh("CharMeshV2_HairScrunchie", () => BuildLoftedZMesh("CharMeshV2_HairScrunchie", new[]
        {
            new LoftRing(-0.011f, 0.031f, 0.031f),
            new LoftRing(0.000f, 0.036f, 0.036f),
            new LoftRing(0.011f, 0.031f, 0.031f)
        }, 12));

        // Headgear & Glasses (fitted cleanly to V2 head dimensions)
        private static Mesh GetMeshScooterHelmetTopDome() => GetOrCreateMesh("CharMeshV2_ScooterHelmetTopDome", () => BuildLoftedYMesh("CharMeshV2_ScooterHelmetTopDome", new[]
        {
            new LoftRing(0.012f, 0.108f, 0.118f, 0f, -0.004f),
            new LoftRing(0.046f, 0.110f, 0.119f, 0f, -0.004f),
            new LoftRing(0.080f, 0.095f, 0.104f, 0f, -0.004f),
            new LoftRing(0.106f, 0.065f, 0.072f, 0f, -0.004f),
            new LoftRing(0.122f, 0.028f, 0.032f, 0f, -0.004f),
            new LoftRing(0.128f, 0.002f, 0.002f, 0f, -0.004f)
        }, 20));

        private static Mesh GetMeshScooterHelmetShell() => GetOrCreateMesh("CharMeshV2_ScooterHelmetShell", () => BuildCurvedArcShellMesh("CharMeshV2_ScooterHelmetShell", new[]
        {
            new ArcRing(-0.042f, 0.105f, 0.114f, -0.004f),
            new ArcRing(-0.008f, 0.111f, 0.120f, -0.004f),
            new ArcRing(0.028f, 0.110f, 0.119f, -0.004f)
        }, 54f, 306f, 18, 0.013f));

        private static Mesh GetMeshHelmetTrimBand() => GetOrCreateMesh("CharMeshV2_HelmetTrimBand", () => BuildCurvedArcShellMesh("CharMeshV2_HelmetTrimBand", new[]
        {
            new ArcRing(-0.018f, 0.107f, 0.116f, -0.004f),
            new ArcRing(0.002f, 0.110f, 0.119f, -0.004f)
        }, 52f, 308f, 16, 0.007f));

        private static Mesh GetMeshScooterHelmetVisor() => GetOrCreateMesh("CharMeshV2_ScooterHelmetVisor", () => BuildCurvedArcShellMesh("CharMeshV2_ScooterHelmetVisor", new[]
        {
            new ArcRing(-0.058f, 0.108f, 0.119f, 0.005f),
            new ArcRing(-0.015f, 0.112f, 0.123f, 0.007f),
            new ArcRing(0.026f, 0.107f, 0.118f, 0.004f)
        }, -62f, 62f, 14, 0.0045f));

        private static Mesh GetMeshKepiCrown() => GetOrCreateMesh("CharMeshV2_KepiCrown", () => BuildLoftedYMesh("CharMeshV2_KepiCrown", new[]
        {
            new LoftRing(0.000f, 0.085f, 0.093f),
            new LoftRing(0.030f, 0.091f, 0.099f, 0f, 0.004f),
            new LoftRing(0.068f, 0.108f, 0.118f, 0f, 0.010f), // iconic flared CSGT képi top
            new LoftRing(0.078f, 0.103f, 0.112f, 0f, 0.010f),
            new LoftRing(0.083f, 0.002f, 0.002f, 0f, 0.007f)
        }, 18));

        private static Mesh GetMeshKepiRedBand() => GetOrCreateMesh("CharMeshV2_KepiRedBand", () => BuildLoftedYMesh("CharMeshV2_KepiRedBand", new[]
        {
            new LoftRing(0.000f, 0.088f, 0.096f),
            new LoftRing(0.030f, 0.092f, 0.100f, 0f, 0.003f)
        }, 18));

        private static Mesh GetMeshKepiPeak() => GetOrCreateMesh("CharMeshV2_KepiPeak", () => BuildCurvedArcShellMesh("CharMeshV2_KepiPeak", new[]
        {
            new ArcRing(-0.008f, 0.110f, 0.142f, 0.010f),
            new ArcRing(0.003f, 0.090f, 0.096f, 0.002f)
        }, -58f, 58f, 14, 0.008f));

        private static Mesh GetMeshGoldStarBadge() => GetOrCreateMesh("CharMeshV2_GoldStarBadge", () => BuildLoftedZMesh("CharMeshV2_GoldStarBadge", new[]
        {
            new LoftRing(-0.0035f, 0.018f, 0.018f),
            new LoftRing(0.0045f, 0.016f, 0.016f),
            new LoftRing(0.0085f, 0.002f, 0.002f)
        }, 10));

        private static Mesh GetMeshGlassesRim() => GetOrCreateMesh("CharMeshV2_GlassesRim", () => BuildCurvedArcShellMesh("CharMeshV2_GlassesRim", new[]
        {
            new ArcRing(-0.0025f, 0.019f, 0.014f),
            new ArcRing(0.0025f, 0.019f, 0.014f)
        }, 0f, 360f, 16, 0.0030f));

        private static Mesh GetMeshGlassesLens() => GetOrCreateMesh("CharMeshV2_GlassesLens", () => BuildLoftedZMesh("CharMeshV2_GlassesLens", new[]
        {
            new LoftRing(-0.0018f, 0.017f, 0.0125f, 0f, 0f, 0.15f),
            new LoftRing(0.0018f, 0.017f, 0.0125f, 0f, 0f, 0.15f)
        }, 12));

        // Props
        private static Mesh GetMeshThinRod(float length, float radius, string keySuffix)
        {
            string key = "CharMeshV2_Rod_" + keySuffix;
            float half = length * 0.5f;
            return GetOrCreateMesh(key, () => BuildLoftedYMesh(key, new[]
            {
                new LoftRing(-half, 0.001f, 0.001f),
                new LoftRing(-half + radius * 0.6f, radius, radius),
                new LoftRing(half - radius * 0.6f, radius, radius),
                new LoftRing(half, 0.001f, 0.001f)
            }, 10));
        }

        private static Mesh GetMeshSpatulaBlade() => GetOrCreateMesh("CharMeshV2_SpatulaBlade", () => BuildLoftedZMesh("CharMeshV2_SpatulaBlade", new[]
        {
            new LoftRing(0.000f, 0.012f, 0.004f),
            new LoftRing(0.022f, 0.036f, 0.0045f, 0f, 0f, 0.30f),
            new LoftRing(0.088f, 0.038f, 0.0040f, 0f, 0f, 0.30f),
            new LoftRing(0.098f, 0.002f, 0.001f)
        }, 10));

        private static Mesh GetMeshLadleBowl() => GetOrCreateMesh("CharMeshV2_LadleBowl", () => BuildCurvedArcShellMesh("CharMeshV2_LadleBowl", new[]
        {
            new ArcRing(-0.036f, 0.008f, 0.008f),
            new ArcRing(-0.028f, 0.032f, 0.032f),
            new ArcRing(-0.010f, 0.048f, 0.048f),
            new ArcRing(0.012f, 0.052f, 0.052f)
        }, 0f, 360f, 14, 0.006f));

        // ======================================================================
        // CORE PROCEDURAL MESH GENERATORS (OUTWARD-VERIFIED WINDING)
        // ======================================================================

        private static Mesh BuildLoftedYMesh(string meshName, LoftRing[] rings, int radialSegments)
        {
            int ringCount = rings.Length;
            int vertsPerRing = radialSegments + 1;
            Vector3[] verts = new Vector3[ringCount * vertsPerRing];
            Vector2[] uvs = new Vector2[verts.Length];

            for (int p = 0; p < ringCount; p++)
            {
                LoftRing r = rings[p];
                float v = ringCount > 1 ? p / (float)(ringCount - 1) : 0f;
                float exp = Mathf.Lerp(1.0f, 0.72f, Mathf.Clamp01(r.Squareness));

                for (int s = 0; s <= radialSegments; s++)
                {
                    float u = s / (float)radialSegments;
                    float theta = u * Mathf.PI * 2f;
                    float c = Mathf.Cos(theta);
                    float sn = Mathf.Sin(theta);

                    if (r.Squareness > 0.001f)
                    {
                        c = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), exp);
                        sn = Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), exp);
                    }

                    int idx = p * vertsPerRing + s;
                    verts[idx] = new Vector3(c * r.Rx + r.Ox, r.Pos, sn * r.Rz + r.Oz);
                    uvs[idx] = new Vector2(u, v);
                }
            }

            int[] tris = new int[(ringCount - 1) * radialSegments * 6];
            int ti = 0;
            for (int p = 0; p < ringCount - 1; p++)
            {
                int rowA = p * vertsPerRing;
                int rowB = (p + 1) * vertsPerRing;
                for (int s = 0; s < radialSegments; s++)
                {
                    int a = rowA + s;
                    int b = rowA + s + 1;
                    int c = rowB + s;
                    int d = rowB + s + 1;

                    // Outward winding for Y-loft (Cross(c-a, b-a) points outward)
                    tris[ti++] = a;
                    tris[ti++] = c;
                    tris[ti++] = b;

                    tris[ti++] = b;
                    tris[ti++] = c;
                    tris[ti++] = d;
                }
            }

            Mesh mesh = new Mesh { name = meshName };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            WeldSeamNormals(mesh, ringCount, vertsPerRing);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildLoftedZMesh(string meshName, LoftRing[] rings, int radialSegments)
        {
            int ringCount = rings.Length;
            int vertsPerRing = radialSegments + 1;
            Vector3[] verts = new Vector3[ringCount * vertsPerRing];
            Vector2[] uvs = new Vector2[verts.Length];

            for (int p = 0; p < ringCount; p++)
            {
                LoftRing r = rings[p];
                float v = ringCount > 1 ? p / (float)(ringCount - 1) : 0f;
                float exp = Mathf.Lerp(1.0f, 0.72f, Mathf.Clamp01(r.Squareness));

                for (int s = 0; s <= radialSegments; s++)
                {
                    float u = s / (float)radialSegments;
                    float theta = u * Mathf.PI * 2f;
                    float c = Mathf.Cos(theta);
                    float sn = Mathf.Sin(theta);

                    if (r.Squareness > 0.001f)
                    {
                        c = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), exp);
                        sn = Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), exp);
                    }

                    int idx = p * vertsPerRing + s;
                    verts[idx] = new Vector3(c * r.Rx + r.Ox, sn * r.Rz + r.Oz, r.Pos);
                    uvs[idx] = new Vector2(u, v);
                }
            }

            int[] tris = new int[(ringCount - 1) * radialSegments * 6];
            int ti = 0;
            for (int p = 0; p < ringCount - 1; p++)
            {
                int rowA = p * vertsPerRing;
                int rowB = (p + 1) * vertsPerRing;
                for (int s = 0; s < radialSegments; s++)
                {
                    int a = rowA + s;
                    int b = rowA + s + 1;
                    int c = rowB + s;
                    int d = rowB + s + 1;

                    // Outward winding for Z-loft (Cross(b-a, c-a) points outward)
                    tris[ti++] = a;
                    tris[ti++] = b;
                    tris[ti++] = c;

                    tris[ti++] = b;
                    tris[ti++] = d;
                    tris[ti++] = c;
                }
            }

            Mesh mesh = new Mesh { name = meshName };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            WeldSeamNormals(mesh, ringCount, vertsPerRing);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildCurvedArcShellMesh(
            string meshName,
            ArcRing[] rings,
            float thetaStartDeg,
            float thetaEndDeg,
            int arcSegments,
            float thickness)
        {
            int ringCount = rings.Length;
            int cols = arcSegments + 1;
            int layerVertCount = ringCount * cols;

            Vector3[] verts = new Vector3[layerVertCount * 2];
            Vector2[] uvs = new Vector2[verts.Length];

            float startRad = thetaStartDeg * Mathf.Deg2Rad;
            float endRad = thetaEndDeg * Mathf.Deg2Rad;
            bool isFullLoop = Mathf.Abs(thetaEndDeg - thetaStartDeg) >= 359.5f;

            for (int p = 0; p < ringCount; p++)
            {
                ArcRing r = rings[p];
                float v = ringCount > 1 ? p / (float)(ringCount - 1) : 0f;
                float innerRx = Mathf.Max(0.001f, r.Rx - thickness);
                float innerRz = Mathf.Max(0.001f, r.Rz - thickness);

                for (int s = 0; s <= arcSegments; s++)
                {
                    float u = s / (float)arcSegments;
                    float theta = Mathf.Lerp(startRad, endRad, u);
                    float sn = Mathf.Sin(theta);
                    float cs = Mathf.Cos(theta);

                    int outerIdx = p * cols + s;
                    int innerIdx = layerVertCount + outerIdx;

                    verts[outerIdx] = new Vector3(sn * r.Rx, r.Y, cs * r.Rz + r.Oz);
                    verts[innerIdx] = new Vector3(sn * innerRx, r.Y, cs * innerRz + r.Oz);
                    uvs[outerIdx] = new Vector2(u, v);
                    uvs[innerIdx] = new Vector2(u, v);
                }
            }

            List<int> tris = new List<int>(layerVertCount * 14);

            // Outer & inner shell faces
            for (int p = 0; p < ringCount - 1; p++)
            {
                int rowA = p * cols;
                int rowB = (p + 1) * cols;
                for (int s = 0; s < arcSegments; s++)
                {
                    int a = rowA + s;
                    int b = rowA + s + 1;
                    int c = rowB + s;
                    int d = rowB + s + 1;

                    // Outer surface (outward winding)
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);

                    // Inner surface (inward-facing solid back)
                    int ia = layerVertCount + a;
                    int ib = layerVertCount + b;
                    int ic = layerVertCount + c;
                    int id = layerVertCount + d;
                    tris.Add(ia); tris.Add(ic); tris.Add(ib);
                    tris.Add(ib); tris.Add(ic); tris.Add(id);
                }
            }

            // Bottom rim (p = 0) & top rim (p = ringCount - 1)
            int lastRow = (ringCount - 1) * cols;
            for (int s = 0; s < arcSegments; s++)
            {
                // Bottom rim outward (-Y)
                int o0 = s;
                int o1 = s + 1;
                int i0 = layerVertCount + o0;
                int i1 = layerVertCount + o1;
                tris.Add(o0); tris.Add(i0); tris.Add(o1);
                tris.Add(o1); tris.Add(i0); tris.Add(i1);

                // Top rim outward (+Y)
                int to0 = lastRow + s;
                int to1 = lastRow + s + 1;
                int ti0 = layerVertCount + to0;
                int ti1 = layerVertCount + to1;
                tris.Add(to0); tris.Add(to1); tris.Add(ti0);
                tris.Add(to1); tris.Add(ti1); tris.Add(ti0);
            }

            // Left & right vertical thickness caps (when arc is open)
            if (!isFullLoop)
            {
                for (int p = 0; p < ringCount - 1; p++)
                {
                    int lo0 = p * cols;
                    int lo1 = (p + 1) * cols;
                    int li0 = layerVertCount + lo0;
                    int li1 = layerVertCount + lo1;
                    tris.Add(lo0); tris.Add(lo1); tris.Add(li0);
                    tris.Add(lo1); tris.Add(li1); tris.Add(li0);

                    int ro0 = p * cols + arcSegments;
                    int ro1 = (p + 1) * cols + arcSegments;
                    int ri0 = layerVertCount + ro0;
                    int ri1 = layerVertCount + ro1;
                    tris.Add(ro0); tris.Add(ri0); tris.Add(ro1);
                    tris.Add(ro1); tris.Add(ri0); tris.Add(ri1);
                }
            }

            Mesh mesh = new Mesh { name = meshName };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            if (isFullLoop)
            {
                WeldSeamNormals(mesh, ringCount, cols);
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void WeldSeamNormals(Mesh mesh, int ringCount, int vertsPerRing)
        {
            Vector3[] normals = mesh.normals;
            if (normals == null || normals.Length < ringCount * vertsPerRing)
            {
                return;
            }

            for (int p = 0; p < ringCount; p++)
            {
                int first = p * vertsPerRing;
                int last = first + vertsPerRing - 1;
                Vector3 avg = normals[first] + normals[last];
                if (avg.sqrMagnitude > 0.0001f)
                {
                    avg.Normalize();
                    normals[first] = avg;
                    normals[last] = avg;
                }
            }

            mesh.normals = normals;
        }

        // ======================================================================
        // PRESET PALETTES, SHARED MATERIALS & EDIT-MODE ASSET PERSISTENCE
        // ======================================================================

        private static CharacterMaterials ResolvePresetMaterials(CharacterVisualPreset preset, Color? primaryAccent)
        {
            CharacterMaterials m = new CharacterMaterials
            {
                EyeWhite = GetOrCreateMaterial("CharMat_EyeWhite", new Color(0.97f, 0.97f, 0.96f, 1f), 0f, 0.45f),
                EyeIris = GetOrCreateMaterial("CharMat_EyeIrisDark", new Color(0.11f, 0.08f, 0.07f, 1f), 0.05f, 0.85f),
                Catchlight = GetOrCreateMaterial("CharMat_EyeCatchlight", new Color(1f, 1f, 1f, 1f), 0f, 0.95f),
                Brow = GetOrCreateMaterial("CharMat_EyebrowDark", new Color(0.14f, 0.10f, 0.08f, 1f), 0f, 0.22f),
                BeltDark = GetOrCreateMaterial("CharMat_LeatherDark", new Color(0.11f, 0.10f, 0.11f, 1f), 0.06f, 0.48f),
                MetalSilver = GetOrCreateMaterial("CharMat_MetalSilver", new Color(0.84f, 0.86f, 0.90f, 1f), 0.88f, 0.84f),
                MetalGold = GetOrCreateMaterial("CharMat_MetalGold", new Color(0.92f, 0.74f, 0.22f, 1f), 0.85f, 0.80f),
                RedBand = GetOrCreateMaterial("CharMat_CsgtCrimson", new Color(0.84f, 0.14f, 0.16f, 1f), 0.02f, 0.34f),
                WhiteClean = GetOrCreateMaterial("CharMat_WhiteClean", new Color(0.96f, 0.96f, 0.95f, 1f), 0f, 0.32f),
                WoodWarm = GetOrCreateMaterial("CharMat_WoodWarm", new Color(0.62f, 0.40f, 0.22f, 1f), 0f, 0.36f),
                ShoeSole = GetOrCreateMaterial("CharMat_SoleLightGray", new Color(0.85f, 0.86f, 0.88f, 1f), 0f, 0.24f),
                Blush = GetOrCreateMaterial("CharMat_CheekBlush", new Color(0.94f, 0.68f, 0.64f, 1f), 0f, 0.16f),
                GlassesFrame = GetOrCreateMaterial("CharMat_GlassesFrame", new Color(0.13f, 0.14f, 0.17f, 1f), 0.65f, 0.78f),
                GlassesLens = GetOrCreateTransparentMaterial("CharMat_GlassesLens", new Color(0.82f, 0.90f, 0.96f, 0.32f), 0.92f)
            };

            switch (preset)
            {
                case CharacterVisualPreset.ManhSales:
                {
                    Color blazerColor = primaryAccent ?? new Color(0.14f, 0.23f, 0.42f, 1f);
                    m.Skin = GetOrCreateMaterial("CharMat_SkinWarmMale", new Color(0.92f, 0.76f, 0.63f, 1f), 0f, 0.18f);
                    m.Hair = GetOrCreateMaterial("CharMat_HairEspresso", new Color(0.10f, 0.08f, 0.08f, 1f), 0f, 0.36f);
                    m.Lip = GetOrCreateMaterial("CharMat_LipNaturalMale", new Color(0.76f, 0.52f, 0.45f, 1f), 0f, 0.22f);
                    m.PrimaryOutfit = GetOrCreateSharedColorMaterial(blazerColor, 0f, 0.24f);
                    m.SecondaryOutfit = GetOrCreateMaterial("CharMat_DressShirtWhite", new Color(0.96f, 0.97f, 0.98f, 1f), 0f, 0.22f);
                    m.TrimAccent = GetOrCreateMaterial("CharMat_TieNavyGold", new Color(0.10f, 0.15f, 0.26f, 1f), 0.05f, 0.38f);
                    m.TrouserOrSkirt = GetOrCreateMaterial("CharMat_ChinosCharcoal", new Color(0.16f, 0.18f, 0.23f, 1f), 0f, 0.20f);
                    m.Shoe = GetOrCreateMaterial("CharMat_SneakerWhite", new Color(0.95f, 0.96f, 0.95f, 1f), 0f, 0.34f);
                    m.HelmetShell = GetOrCreateMaterial("CharMat_ManhHelmetSlate", new Color(0.18f, 0.22f, 0.28f, 1f), 0.08f, 0.68f);
                    m.HelmetVisor = GetOrCreateTransparentMaterial("CharMat_HelmetVisorSmoke", new Color(0.12f, 0.16f, 0.22f, 0.62f), 0.92f);
                    break;
                }

                case CharacterVisualPreset.LinhGirlfriend:
                {
                    Color cardiganColor = primaryAccent ?? new Color(0.92f, 0.63f, 0.62f, 1f);
                    m.Skin = GetOrCreateMaterial("CharMat_SkinWarmFair", new Color(0.95f, 0.81f, 0.71f, 1f), 0f, 0.18f);
                    m.Hair = GetOrCreateMaterial("CharMat_HairChestnut", new Color(0.18f, 0.11f, 0.09f, 1f), 0f, 0.38f);
                    m.Lip = GetOrCreateMaterial("CharMat_LipSoftRose", new Color(0.86f, 0.48f, 0.50f, 1f), 0f, 0.35f);
                    m.PrimaryOutfit = GetOrCreateSharedColorMaterial(cardiganColor, 0f, 0.20f);
                    m.SecondaryOutfit = GetOrCreateMaterial("CharMat_DressCreamIvory", new Color(0.97f, 0.94f, 0.88f, 1f), 0f, 0.22f);
                    m.TrimAccent = GetOrCreateMaterial("CharMat_LinhRibbonRose", new Color(0.86f, 0.52f, 0.54f, 1f), 0f, 0.28f);
                    m.TrouserOrSkirt = m.Skin;
                    m.Shoe = GetOrCreateMaterial("CharMat_FlatsCreamBlush", new Color(0.93f, 0.86f, 0.82f, 1f), 0f, 0.34f);
                    m.ShoeSole = GetOrCreateMaterial("CharMat_SoleTan", new Color(0.68f, 0.56f, 0.46f, 1f), 0f, 0.22f);
                    m.HelmetShell = GetOrCreateMaterial("CharMat_LinhHelmetMint", new Color(0.62f, 0.87f, 0.80f, 1f), 0.06f, 0.72f);
                    m.HelmetVisor = GetOrCreateTransparentMaterial("CharMat_HelmetVisorClear", new Color(0.74f, 0.84f, 0.88f, 0.46f), 0.94f);
                    break;
                }

                case CharacterVisualPreset.Receptionist789:
                {
                    Color aoDaiColor = primaryAccent ?? new Color(0.82f, 0.25f, 0.27f, 1f);
                    m.Skin = GetOrCreateMaterial("CharMat_SkinWarmFair", new Color(0.95f, 0.81f, 0.71f, 1f), 0f, 0.18f);
                    m.Hair = GetOrCreateMaterial("CharMat_HairJetBlack", new Color(0.08f, 0.07f, 0.08f, 1f), 0f, 0.42f);
                    m.Lip = GetOrCreateMaterial("CharMat_LipCoralRed", new Color(0.84f, 0.32f, 0.34f, 1f), 0f, 0.40f);
                    m.PrimaryOutfit = GetOrCreateSharedColorMaterial(aoDaiColor, 0.04f, 0.34f);
                    m.SecondaryOutfit = GetOrCreateMaterial("CharMat_SilkIvory", new Color(0.97f, 0.95f, 0.90f, 1f), 0.03f, 0.36f);
                    m.TrimAccent = m.MetalGold;
                    m.TrouserOrSkirt = m.SecondaryOutfit;
                    m.Shoe = GetOrCreateMaterial("CharMat_HeelsNudeDark", new Color(0.24f, 0.19f, 0.18f, 1f), 0.05f, 0.50f);
                    m.ShoeSole = m.BeltDark;
                    break;
                }

                case CharacterVisualPreset.CafeClient:
                {
                    Color suitColor = primaryAccent ?? new Color(0.22f, 0.25f, 0.31f, 1f);
                    m.Skin = GetOrCreateMaterial("CharMat_SkinWarmMale", new Color(0.92f, 0.76f, 0.63f, 1f), 0f, 0.18f);
                    m.Hair = GetOrCreateMaterial("CharMat_HairEspresso", new Color(0.10f, 0.08f, 0.08f, 1f), 0f, 0.38f);
                    m.Lip = GetOrCreateMaterial("CharMat_LipNaturalMale", new Color(0.76f, 0.52f, 0.45f, 1f), 0f, 0.22f);
                    m.PrimaryOutfit = GetOrCreateSharedColorMaterial(suitColor, 0f, 0.26f);
                    m.SecondaryOutfit = GetOrCreateMaterial("CharMat_ShirtPaleBlue", new Color(0.88f, 0.93f, 0.98f, 1f), 0f, 0.22f);
                    m.TrimAccent = GetOrCreateMaterial("CharMat_TieBurgundy", new Color(0.52f, 0.14f, 0.18f, 1f), 0.05f, 0.40f);
                    m.TrouserOrSkirt = GetOrCreateMaterial("CharMat_TrouserSlate", new Color(0.18f, 0.20f, 0.24f, 1f), 0f, 0.22f);
                    m.Shoe = GetOrCreateMaterial("CharMat_OxfordEspresso", new Color(0.19f, 0.13f, 0.10f, 1f), 0.08f, 0.54f);
                    m.ShoeSole = m.BeltDark;
                    break;
                }

                case CharacterVisualPreset.PoliceCsgt:
                {
                    Color khakiColor = primaryAccent ?? new Color(0.84f, 0.71f, 0.29f, 1f);
                    m.Skin = GetOrCreateMaterial("CharMat_SkinSunTanned", new Color(0.88f, 0.70f, 0.56f, 1f), 0f, 0.18f);
                    m.Hair = GetOrCreateMaterial("CharMat_HairJetBlack", new Color(0.08f, 0.07f, 0.08f, 1f), 0f, 0.30f);
                    m.Lip = GetOrCreateMaterial("CharMat_LipNaturalMale", new Color(0.76f, 0.52f, 0.45f, 1f), 0f, 0.20f);
                    m.PrimaryOutfit = GetOrCreateSharedColorMaterial(khakiColor, 0f, 0.24f);
                    m.SecondaryOutfit = m.PrimaryOutfit;
                    m.TrimAccent = m.RedBand;
                    m.TrouserOrSkirt = GetOrCreateMaterial("CharMat_CsgtTrouserKhaki", new Color(0.70f, 0.57f, 0.22f, 1f), 0f, 0.22f);
                    m.Shoe = GetOrCreateMaterial("CharMat_PoliceBootBlack", new Color(0.09f, 0.09f, 0.10f, 1f), 0.12f, 0.62f);
                    m.ShoeSole = m.BeltDark;
                    break;
                }

                case CharacterVisualPreset.PhoVendor:
                {
                    Color apronColor = primaryAccent ?? new Color(0.62f, 0.18f, 0.18f, 1f);
                    m.Skin = GetOrCreateMaterial("CharMat_SkinSunTanned", new Color(0.88f, 0.70f, 0.56f, 1f), 0f, 0.18f);
                    m.Hair = GetOrCreateMaterial("CharMat_HairEspresso", new Color(0.10f, 0.08f, 0.08f, 1f), 0f, 0.30f);
                    m.Lip = GetOrCreateMaterial("CharMat_LipNaturalMale", new Color(0.76f, 0.52f, 0.45f, 1f), 0f, 0.20f);
                    m.PrimaryOutfit = GetOrCreateSharedColorMaterial(apronColor, 0f, 0.20f);
                    m.SecondaryOutfit = GetOrCreateMaterial("CharMat_VendorShirtCream", new Color(0.93f, 0.92f, 0.87f, 1f), 0f, 0.18f);
                    m.TrimAccent = GetOrCreateMaterial("CharMat_ApronPocketDark", new Color(0.46f, 0.12f, 0.13f, 1f), 0f, 0.20f);
                    m.TrouserOrSkirt = GetOrCreateMaterial("CharMat_TrouserDark", new Color(0.17f, 0.19f, 0.22f, 1f), 0f, 0.18f);
                    m.Shoe = GetOrCreateMaterial("CharMat_KitchenSlipOn", new Color(0.15f, 0.16f, 0.18f, 1f), 0f, 0.26f);
                    m.ShoeSole = m.BeltDark;
                    break;
                }

                case CharacterVisualPreset.Shopkeeper:
                {
                    Color apronColor = primaryAccent ?? new Color(0.82f, 0.54f, 0.18f, 1f);
                    m.Skin = GetOrCreateMaterial("CharMat_SkinWarmFair", new Color(0.95f, 0.81f, 0.71f, 1f), 0f, 0.18f);
                    m.Hair = GetOrCreateMaterial("CharMat_HairChestnut", new Color(0.18f, 0.11f, 0.09f, 1f), 0f, 0.34f);
                    m.Lip = GetOrCreateMaterial("CharMat_LipSoftRose", new Color(0.86f, 0.48f, 0.50f, 1f), 0f, 0.32f);
                    m.PrimaryOutfit = GetOrCreateSharedColorMaterial(apronColor, 0f, 0.22f);
                    m.SecondaryOutfit = GetOrCreateMaterial("CharMat_ShopShirtMint", new Color(0.87f, 0.94f, 0.91f, 1f), 0f, 0.20f);
                    m.TrimAccent = GetOrCreateMaterial("CharMat_ShopPocketAmber", new Color(0.68f, 0.42f, 0.12f, 1f), 0f, 0.22f);
                    m.TrouserOrSkirt = GetOrCreateMaterial("CharMat_ChinosNavy", new Color(0.16f, 0.22f, 0.34f, 1f), 0f, 0.20f);
                    m.Shoe = GetOrCreateMaterial("CharMat_SneakerWhite", new Color(0.95f, 0.96f, 0.95f, 1f), 0f, 0.32f);
                    break;
                }

                case CharacterVisualPreset.GymTrainer:
                {
                    Color poloColor = primaryAccent ?? new Color(0.15f, 0.18f, 0.22f, 1f);
                    m.Skin = GetOrCreateMaterial("CharMat_SkinSunTanned", new Color(0.88f, 0.70f, 0.56f, 1f), 0f, 0.18f);
                    m.Hair = GetOrCreateMaterial("CharMat_HairJetBlack", new Color(0.08f, 0.07f, 0.08f, 1f), 0f, 0.34f);
                    m.Lip = GetOrCreateMaterial("CharMat_LipNaturalMale", new Color(0.76f, 0.52f, 0.45f, 1f), 0f, 0.20f);
                    m.PrimaryOutfit = GetOrCreateSharedColorMaterial(poloColor, 0f, 0.24f);
                    m.SecondaryOutfit = m.PrimaryOutfit;
                    m.TrimAccent = GetOrCreateMaterial("CharMat_GymEmerald", new Color(0.14f, 0.72f, 0.46f, 1f), 0.04f, 0.36f);
                    m.TrouserOrSkirt = GetOrCreateMaterial("CharMat_TrackPantsCharcoal", new Color(0.12f, 0.14f, 0.18f, 1f), 0f, 0.22f);
                    m.Shoe = GetOrCreateMaterial("CharMat_SneakerWhite", new Color(0.95f, 0.96f, 0.95f, 1f), 0f, 0.34f);
                    break;
                }

                case CharacterVisualPreset.GoldmoonColleague:
                default:
                {
                    Color shirtColor = primaryAccent ?? new Color(0.42f, 0.60f, 0.80f, 1f);
                    m.Skin = GetOrCreateMaterial("CharMat_SkinWarmMale", new Color(0.92f, 0.76f, 0.63f, 1f), 0f, 0.18f);
                    m.Hair = GetOrCreateMaterial("CharMat_HairEspresso", new Color(0.10f, 0.08f, 0.08f, 1f), 0f, 0.34f);
                    m.Lip = GetOrCreateMaterial("CharMat_LipNaturalMale", new Color(0.76f, 0.52f, 0.45f, 1f), 0f, 0.22f);
                    m.PrimaryOutfit = GetOrCreateSharedColorMaterial(shirtColor, 0f, 0.22f);
                    m.SecondaryOutfit = m.PrimaryOutfit;
                    m.TrimAccent = GetOrCreateMaterial("CharMat_GoldmoonNavy", new Color(0.10f, 0.17f, 0.34f, 1f), 0.04f, 0.36f);
                    m.TrouserOrSkirt = GetOrCreateMaterial("CharMat_ChinosCharcoal", new Color(0.16f, 0.18f, 0.23f, 1f), 0f, 0.20f);
                    m.Shoe = GetOrCreateMaterial("CharMat_LoaferSlate", new Color(0.22f, 0.22f, 0.25f, 1f), 0.05f, 0.42f);
                    m.ShoeSole = m.BeltDark;
                    break;
                }
            }

            return m;
        }

        internal static Material GetOrCreateSharedColorMaterial(Color color, float metallic, float smoothness)
        {
            string hex = ColorUtility.ToHtmlStringRGB(color);
            int sBucket = Mathf.RoundToInt(Mathf.Clamp01(smoothness) * 100f);
            string name = $"CharMat_Accent_{hex}_S{sBucket:00}";
            return GetOrCreateMaterial(name, color, metallic, smoothness);
        }

        private static Material GetOrCreateMaterial(string matName, Color color, float metallic, float smoothness)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                if (EditorMaterials.TryGetValue(matName, out Material cachedEd) && cachedEd != null)
                {
                    return cachedEd;
                }

                EnsureEditorFolder(EditorMaterialsDir);
                string assetPath = $"{EditorMaterialsDir}/{matName}.mat";
                Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                if (existing != null)
                {
                    ApplyLitProperties(existing, color, metallic, smoothness, false);
                    EditorMaterials[matName] = existing;
                    return existing;
                }

                Material created = CreateNewLitMaterial(matName, color, metallic, smoothness, false);
                AssetDatabase.CreateAsset(created, assetPath);
                EditorUtility.SetDirty(created);
                _createdEditorAssetThisCall = true;
                EditorMaterials[matName] = created;
                return created;
            }
#endif

            if (RuntimeMaterials.TryGetValue(matName, out Material cachedRt) && cachedRt != null)
            {
                return cachedRt;
            }

            Material rtMat = CreateNewLitMaterial(matName, color, metallic, smoothness, false);
            RuntimeMaterials[matName] = rtMat;
            return rtMat;
        }

        private static Material GetOrCreateTransparentMaterial(string matName, Color rgba, float smoothness)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                if (EditorMaterials.TryGetValue(matName, out Material cachedEd) && cachedEd != null)
                {
                    return cachedEd;
                }

                EnsureEditorFolder(EditorMaterialsDir);
                string assetPath = $"{EditorMaterialsDir}/{matName}.mat";
                Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                if (existing != null)
                {
                    ApplyLitProperties(existing, rgba, 0.05f, smoothness, true);
                    EditorMaterials[matName] = existing;
                    return existing;
                }

                Material created = CreateNewLitMaterial(matName, rgba, 0.05f, smoothness, true);
                AssetDatabase.CreateAsset(created, assetPath);
                EditorUtility.SetDirty(created);
                _createdEditorAssetThisCall = true;
                EditorMaterials[matName] = created;
                return created;
            }
#endif

            if (RuntimeMaterials.TryGetValue(matName, out Material cachedRt) && cachedRt != null)
            {
                return cachedRt;
            }

            Material rtMat = CreateNewLitMaterial(matName, rgba, 0.05f, smoothness, true);
            RuntimeMaterials[matName] = rtMat;
            return rtMat;
        }

        private static Mesh GetOrCreateMesh(string meshKey, Func<Mesh> generator)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                if (EditorMeshes.TryGetValue(meshKey, out Mesh cachedEd) && cachedEd != null)
                {
                    return cachedEd;
                }

                EnsureEditorFolder(EditorMeshesDir);
                string assetPath = $"{EditorMeshesDir}/{meshKey}.asset";
                Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
                if (existing != null)
                {
                    EditorMeshes[meshKey] = existing;
                    return existing;
                }

                Mesh created = generator();
                AssetDatabase.CreateAsset(created, assetPath);
                EditorUtility.SetDirty(created);
                _createdEditorAssetThisCall = true;
                EditorMeshes[meshKey] = created;
                return created;
            }
#endif

            if (RuntimeMeshes.TryGetValue(meshKey, out Mesh cachedRt) && cachedRt != null)
            {
                return cachedRt;
            }

            Mesh rtMesh = generator();
            RuntimeMeshes[meshKey] = rtMesh;
            return rtMesh;
        }

        private static Material CreateNewLitMaterial(string name, Color color, float metallic, float smoothness, bool transparent)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Standard")
                         ?? Shader.Find("Sprites/Default");
            Material mat = new Material(shader) { name = name };
            ApplyLitProperties(mat, color, metallic, smoothness, transparent);
            return mat;
        }

        private static void ApplyLitProperties(Material mat, Color color, float metallic, float smoothness, bool transparent)
        {
            if (mat.HasProperty(BaseColorProp)) mat.SetColor(BaseColorProp, color);
            if (mat.HasProperty(ColorProp)) mat.SetColor(ColorProp, color);
            if (mat.HasProperty(MetallicProp)) mat.SetFloat(MetallicProp, metallic);
            if (mat.HasProperty(SmoothnessProp)) mat.SetFloat(SmoothnessProp, smoothness);
            if (mat.HasProperty(GlossinessProp)) mat.SetFloat(GlossinessProp, smoothness);

            if (transparent)
            {
                if (mat.HasProperty(SurfaceProp)) mat.SetFloat(SurfaceProp, 1f);
                if (mat.HasProperty(BlendProp)) mat.SetFloat(BlendProp, 0f);
                if (mat.HasProperty(SrcBlendProp)) mat.SetInt(SrcBlendProp, (int)BlendMode.SrcAlpha);
                if (mat.HasProperty(DstBlendProp)) mat.SetInt(DstBlendProp, (int)BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty(ZWriteProp)) mat.SetInt(ZWriteProp, 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
        }

#if UNITY_EDITOR
        private static void EnsureEditorFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
#endif

        // ======================================================================
        // HIERARCHY HELPERS (ZERO COLLIDERS)
        // ======================================================================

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

        private static Renderer CreateMeshPart(
            string name,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Mesh mesh,
            Material material,
            bool castShadows)
        {
            GameObject go = new GameObject(name);
            Transform tr = go.transform;
            tr.SetParent(parent, false);
            tr.localPosition = localPos;
            tr.localRotation = localRot;
            tr.localScale = localScale;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
            return mr;
        }
    }
}
