using System.Collections.Generic;
using PRJ3.Scooter;
using PRJ3.Simulator;
using UnityEngine;
using UnityEngine.Rendering;

namespace PRJ3.Player
{
    /// <summary>
    /// Sculpted procedural 3D first-person arms & hands with analytical 2-bone IK, tapered lofted meshes,
    /// left-wrist dress watch, 5 articulated fingers per hand, smooth scooter mount/dismount grip blending,
    /// Eat Sausage & Brush/Wash action animations, and defensive crash/fall reflex poses.
    /// Zero colliders, ShadowCastingMode.Off, URP Lit materials only.
    /// </summary>
    public class FirstPersonHandsRig : MonoBehaviour
    {
        [Header("Camera & Proportions")]
        [SerializeField] private Transform referenceCamera;
        [SerializeField] private float upperArmLength = 0.40f;
        [SerializeField] private float forearmLength = 0.38f;

        [Header("Styling")]
        [SerializeField] private Color skinColor = new Color(0.90f, 0.72f, 0.58f, 1f);
        [SerializeField] private Color skinWarmColor = new Color(0.86f, 0.65f, 0.51f, 1f);
        [SerializeField] private Color sleeveColor = new Color(0.17f, 0.20f, 0.26f, 1f);
        [SerializeField] private Color cuffColor = new Color(0.24f, 0.28f, 0.35f, 1f);

        private sealed class FingerRig
        {
            public Transform ProximalPivot;
            public Transform DistalPivot;
            public Quaternion ProximalBaseRot;
            public Quaternion DistalBaseRot;
        }

        private sealed class ArmVisual
        {
            public float SideSign;
            public Transform Root;
            public Transform UpperArm;
            public Transform Forearm;
            public Transform HandRoot;
            public Transform WristAttachPoint;

            public FingerRig Thumb;
            public FingerRig Index;
            public FingerRig Middle;
            public FingerRig Ring;
            public FingerRig Pinky;
        }

        private Transform _armsRoot;
        private ArmVisual _leftArm;
        private ArmVisual _rightArm;
        private bool _built;

        // Reusable action props (hidden except during active animation)
        private GameObject _plateProp;
        private GameObject _forkProp;
        private Transform _sausageVisual;
        private Transform[] _steamPuffs;
        private GameObject _toothbrushProp;
        private Transform[] _foamPuffs;
        private GameObject _waterSplashRoot;
        private Transform[] _waterDroplets;
        private Vector3[] _waterDropDirs;

        // Reusable Hanoi Phở props (EatPho ~2.8s)
        private GameObject _phoBowlProp;
        private Transform[] _phoSteamPuffs;
        private GameObject _phoChopsticksProp;
        private Transform _phoUpperChopstick;
        private Quaternion _phoUpperChopstickBaseRot = Quaternion.identity;
        private GameObject _phoBiteVisual;

        // Reusable Honda/Hanoi Half-Face Helmet prop (PutOnHelmet ~1.15s, TakeOffHelmet ~1.05s)
        private GameObject _helmetProp;
        private GameObject _helmetShellGroup;
        private Transform _helmetVisorPivot;
        private Transform _helmetLeftGripAnchor;
        private Transform _helmetRightGripAnchor;

        // Reusable Gym Workout props (zero-collider URP Lit, ShadowCastingMode.Off)
        private GameObject _barbellProp;
        private Transform _barbellLeftGripAnchor;
        private Transform _barbellRightGripAnchor;
        private GameObject _leftDumbbellProp;
        private GameObject _rightDumbbellProp;
        private GameObject _pullUpBarProp;
        private Transform _pullUpLeftGripAnchor;
        private Transform _pullUpRightGripAnchor;

        // Live gym camera vertical lift & pitch offsets read by NetworkPlayerController
        private float _gymCamVerticalOffset;
        private float _gymCamPitchOffset;

        // Runtime generated meshes owned by this rig (cleaned up on OnDestroy)
        private readonly List<Mesh> _generatedMeshes = new List<Mesh>();

        private float _smoothedThrottle;
        private float _smoothedBrake;

        // Active 1st-person action animation state
        public FirstPersonActionAnimType ActiveActionAnim { get; private set; } = FirstPersonActionAnimType.None;
        public bool IsPlayingActionAnimation => ActiveActionAnim != FirstPersonActionAnimType.None;
        public float ActionAnimProgress01 => _actionDuration > 0.001f ? Mathf.Clamp01(_actionElapsed / _actionDuration) : 0f;

        private float _actionElapsed;
        private float _actionDuration;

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

        private void Awake()
        {
            EnsureBuilt();
        }

        private void OnDestroy()
        {
            DestroyPropObject(ref _barbellProp);
            DestroyPropObject(ref _leftDumbbellProp);
            DestroyPropObject(ref _rightDumbbellProp);
            DestroyPropObject(ref _pullUpBarProp);

            for (int i = 0; i < _generatedMeshes.Count; i++)
            {
                if (_generatedMeshes[i] != null)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(_generatedMeshes[i]);
                    }
                    else
                    {
                        DestroyImmediate(_generatedMeshes[i]);
                    }
                }
            }

            _generatedMeshes.Clear();
        }

        private static void DestroyPropObject(ref GameObject prop)
        {
            if (prop == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(prop);
            }
            else
            {
                DestroyImmediate(prop);
            }
            prop = null;
        }

        public static bool IsGymActionAnim(FirstPersonActionAnimType animType)
        {
            return animType == FirstPersonActionAnimType.GymTreadmillRun ||
                   animType == FirstPersonActionAnimType.GymBenchPress ||
                   animType == FirstPersonActionAnimType.GymDumbbellCurl ||
                   animType == FirstPersonActionAnimType.GymPullUp;
        }

        /// <summary>
        /// Smooth camera vertical lift/bob offset (meters) driven by active 1P Gym workout animations
        /// (cardio running bob on treadmill, slight bench settle, genuine body rise/fall during pull-ups).
        /// </summary>
        public float GetGymCameraVerticalOffset()
        {
            return IsGymActionAnim(ActiveActionAnim) ? _gymCamVerticalOffset : 0f;
        }

        /// <summary>
        /// Smooth camera pitch offset (degrees; negative = looking up) driven by active 1P Gym workout animations.
        /// </summary>
        public float GetGymCameraPitchOffset()
        {
            return IsGymActionAnim(ActiveActionAnim) ? _gymCamPitchOffset : 0f;
        }

        /// <summary>
        /// Shows or hides both first-person arms and hands.
        /// </summary>
        public void SetVisible(bool visible)
        {
            EnsureBuilt();
            if (_armsRoot != null && _armsRoot.gameObject.activeSelf != visible)
            {
                _armsRoot.gameObject.SetActive(visible);
            }
        }

        /// <summary>
        /// Triggers a scripted 1st-person hand action animation (EatSausage, BrushAndWash, EatPho, PutOnHelmet, or TakeOffHelmet).
        /// Pass durationSeconds &lt;= 0 to use the default choreography duration.
        /// </summary>
        public void PlayActionAnimation(FirstPersonActionAnimType animType, float durationSeconds = -1f)
        {
            EnsureBuilt();

            if (animType == FirstPersonActionAnimType.None)
            {
                StopActionAnimation();
                return;
            }

            ActiveActionAnim = animType;
            _actionElapsed = 0f;
            _gymCamVerticalOffset = 0f;
            _gymCamPitchOffset = 0f;
            if (durationSeconds > 0.1f)
            {
                _actionDuration = durationSeconds;
            }
            else if (animType == FirstPersonActionAnimType.GymTreadmillRun)
            {
                _actionDuration = 3.6f;
            }
            else if (animType == FirstPersonActionAnimType.GymBenchPress)
            {
                _actionDuration = 3.8f;
            }
            else if (animType == FirstPersonActionAnimType.GymDumbbellCurl)
            {
                _actionDuration = 3.6f;
            }
            else if (animType == FirstPersonActionAnimType.GymPullUp)
            {
                _actionDuration = 3.8f;
            }
            else if (animType == FirstPersonActionAnimType.PutOnHelmet)
            {
                _actionDuration = 1.15f;
            }
            else if (animType == FirstPersonActionAnimType.TakeOffHelmet)
            {
                _actionDuration = 1.05f;
            }
            else if (animType == FirstPersonActionAnimType.EatPho)
            {
                _actionDuration = 2.8f;
            }
            else if (animType == FirstPersonActionAnimType.BrushAndWash)
            {
                _actionDuration = 2.6f;
            }
            else
            {
                _actionDuration = 2.5f;
            }

            if (_armsRoot != null && !_armsRoot.gameObject.activeSelf)
            {
                _armsRoot.gameObject.SetActive(true);
            }

            ApplyActionPropVisibility(animType);
        }

        /// <summary>
        /// Immediately cancels any active 1st-person action animation and hides its props.
        /// </summary>
        public void StopActionAnimation()
        {
            ActiveActionAnim = FirstPersonActionAnimType.None;
            _actionElapsed = 0f;
            _actionDuration = 0f;
            _gymCamVerticalOffset = 0f;
            _gymCamPitchOffset = 0f;
            ApplyActionPropVisibility(FirstPersonActionAnimType.None);
        }

        /// <summary>
        /// Advances the active action animation timer and updates arm/hand/prop poses.
        /// Returns true while an action animation is still actively driving the hands.
        /// </summary>
        public bool UpdateActionAnimation(float deltaTime)
        {
            if (!IsPlayingActionAnimation)
            {
                return false;
            }

            EnsureBuilt();
            Transform cam = ResolveCameraTransform();
            if (cam == null || _armsRoot == null)
            {
                return false;
            }

            if (!_armsRoot.gameObject.activeSelf)
            {
                _armsRoot.gameObject.SetActive(true);
            }

            _actionElapsed += Mathf.Max(0f, deltaTime);
            if (_actionElapsed >= _actionDuration)
            {
                StopActionAnimation();
                return false;
            }

            float progress = Mathf.Clamp01(_actionElapsed / Mathf.Max(0.01f, _actionDuration));
            if (ActiveActionAnim == FirstPersonActionAnimType.EatSausage)
            {
                EvaluateEatSausagePose(cam, progress, _actionElapsed);
            }
            else if (ActiveActionAnim == FirstPersonActionAnimType.BrushAndWash)
            {
                EvaluateBrushAndWashPose(cam, _actionElapsed, _actionDuration);
            }
            else if (ActiveActionAnim == FirstPersonActionAnimType.EatPho)
            {
                EvaluateEatPhoPose(cam, progress, _actionElapsed);
            }
            else if (ActiveActionAnim == FirstPersonActionAnimType.PutOnHelmet)
            {
                EvaluatePutOnHelmetPose(cam, progress);
            }
            else if (ActiveActionAnim == FirstPersonActionAnimType.TakeOffHelmet)
            {
                EvaluateTakeOffHelmetPose(cam, progress);
            }
            else if (ActiveActionAnim == FirstPersonActionAnimType.GymTreadmillRun)
            {
                EvaluateGymTreadmillRunPose(cam, progress, _actionElapsed);
            }
            else if (ActiveActionAnim == FirstPersonActionAnimType.GymBenchPress)
            {
                EvaluateGymBenchPressPose(cam, progress, _actionElapsed);
            }
            else if (ActiveActionAnim == FirstPersonActionAnimType.GymDumbbellCurl)
            {
                EvaluateGymDumbbellCurlPose(cam, progress, _actionElapsed);
            }
            else if (ActiveActionAnim == FirstPersonActionAnimType.GymPullUp)
            {
                EvaluateGymPullUpPose(cam, progress, _actionElapsed);
            }

            return true;
        }

        /// <summary>
        /// Positions both hands naturally near the lower-left and lower-right edges of camera view with subtle walking sway.
        /// If a 1st-person action animation (EatSausage / BrushAndWash) is active, advances and renders it instead.
        /// </summary>
        public void SetWalkingPose(float moveSpeedNormalized, float time)
        {
            EnsureBuilt();
            Transform cam = ResolveCameraTransform();
            if (cam == null || _armsRoot == null || !_armsRoot.gameObject.activeSelf)
            {
                return;
            }

            if (IsPlayingActionAnimation && UpdateActionAnimation(Time.deltaTime))
            {
                return;
            }

            ApplyActionPropVisibility(FirstPersonActionAnimType.None);

            float speed = Mathf.Clamp01(moveSpeedNormalized);
            float walkCycle = time * 7.2f;
            float idleBreath = Mathf.Sin(time * 2.1f) * 0.006f;

            float swayY = Mathf.Abs(Mathf.Sin(walkCycle)) * 0.020f * speed;
            float swayZ = Mathf.Sin(walkCycle) * 0.036f * speed;
            float swayX = Mathf.Cos(walkCycle) * 0.011f * speed;

            float dt = Time.deltaTime;
            float decay = 1f - Mathf.Exp(-14f * dt);
            _smoothedThrottle = Mathf.Lerp(_smoothedThrottle, 0f, decay);
            _smoothedBrake = Mathf.Lerp(_smoothedBrake, 0f, decay);

            // Natural relaxed curved fingers while walking/standing
            float relaxBreath = 0.30f + Mathf.Sin(time * 1.9f) * 0.03f;
            SetHandFingerCurls(_leftArm, 0.24f, relaxBreath, relaxBreath + 0.04f, relaxBreath + 0.08f, relaxBreath + 0.12f);
            SetHandFingerCurls(_rightArm, 0.24f, relaxBreath, relaxBreath + 0.04f, relaxBreath + 0.08f, relaxBreath + 0.12f);

            // Left hand & arm (lower-left corner, wristwatch slightly visible on wrist)
            Vector3 leftHandWorld = cam.TransformPoint(new Vector3(-0.30f + swayX, -0.34f + idleBreath + swayY, 0.44f + swayZ));
            Quaternion leftHandRot = cam.rotation * Quaternion.Euler(14f - swayZ * 135f, 16f, -14f);
            _leftArm.HandRoot.SetPositionAndRotation(leftHandWorld, leftHandRot);

            Vector3 leftShoulder = cam.TransformPoint(new Vector3(-0.26f, -0.32f, -0.05f));
            Vector3 leftPole = cam.TransformPoint(new Vector3(-0.56f, -0.50f, 0.16f));
            SolveTwoBoneArmIK(_leftArm, leftShoulder, _leftArm.WristAttachPoint.position, leftPole);

            // Right hand & arm (lower-right corner, opposite walk phase)
            Vector3 rightHandWorld = cam.TransformPoint(new Vector3(0.30f - swayX, -0.34f + idleBreath + swayY, 0.44f - swayZ));
            Quaternion rightHandRot = cam.rotation * Quaternion.Euler(14f + swayZ * 135f, -16f, 14f);
            _rightArm.HandRoot.SetPositionAndRotation(rightHandWorld, rightHandRot);

            Vector3 rightShoulder = cam.TransformPoint(new Vector3(0.26f, -0.32f, -0.05f));
            Vector3 rightPole = cam.TransformPoint(new Vector3(0.56f, -0.50f, 0.16f));
            SolveTwoBoneArmIK(_rightArm, rightShoulder, _rightArm.WristAttachPoint.position, rightPole);
        }

        /// <summary>
        /// Locks both hands directly onto the scooter's handlebar grips (mountBlend = 1).
        /// Preserved overload for backward compatibility.
        /// </summary>
        public void SetRidingPose(ScooterRigRefs scooterRig, float steer, float throttle, float brake)
        {
            SetRidingPose(scooterRig, steer, throttle, brake, 1f);
        }

        /// <summary>
        /// Smoothly blends both sculpted hands from waist/sides (mountBlend = 0) onto the scooter handlebar grips
        /// (mountBlend = 1) with natural 2-bone IK, right-hand throttle wrist twist, and left-hand index+middle
        /// finger curl onto the left brake lever.
        /// </summary>
        public void SetRidingPose(ScooterRigRefs scooterRig, float steer, float throttle, float brake, float mountBlend)
        {
            EnsureBuilt();
            Transform cam = ResolveCameraTransform();
            if (cam == null || scooterRig == null || scooterRig.LeftHandGrip == null || scooterRig.RightHandGrip == null)
            {
                return;
            }

            if (IsPlayingActionAnimation)
            {
                if (IsHelmetActionAnim(ActiveActionAnim))
                {
                    if (UpdateActionAnimation(Time.deltaTime))
                    {
                        return;
                    }
                }
                else
                {
                    StopActionAnimation();
                }
            }

            ApplyActionPropVisibility(FirstPersonActionAnimType.None);

            if (_armsRoot != null && !_armsRoot.gameObject.activeSelf)
            {
                _armsRoot.gameObject.SetActive(true);
            }

            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(mountBlend));
            float dt = Time.deltaTime;
            float smooth = 1f - Mathf.Exp(-20f * dt);
            _smoothedThrottle = Mathf.Lerp(_smoothedThrottle, Mathf.Clamp01(throttle) * blend, smooth);
            _smoothedBrake = Mathf.Lerp(_smoothedBrake, Mathf.Clamp01(brake) * blend, smooth);

            float steerShift = Mathf.Clamp(steer, -1f, 1f) * 0.025f * blend;
            Vector3 leftShoulder = cam.TransformPoint(new Vector3(-0.26f + steerShift, -0.28f, -0.05f));
            Vector3 rightShoulder = cam.TransformPoint(new Vector3(0.26f + steerShift, -0.28f, -0.05f));
            Vector3 leftPole = cam.TransformPoint(new Vector3(-0.56f, -0.44f, 0.18f));
            Vector3 rightPole = cam.TransformPoint(new Vector3(0.56f, -0.44f, 0.18f));

            // Arc lift during mount/dismount so hands clear the front apron smoothly
            Vector3 mountArcLift = cam.up * (Mathf.Sin(blend * Mathf.PI) * 0.055f);

            // Waist/side resting pose (mountBlend == 0)
            Vector3 leftWaistPos = cam.TransformPoint(new Vector3(-0.31f, -0.35f, 0.36f));
            Quaternion leftWaistRot = cam.rotation * Quaternion.Euler(16f, 16f, -14f);
            Vector3 rightWaistPos = cam.TransformPoint(new Vector3(0.31f, -0.35f, 0.36f));
            Quaternion rightWaistRot = cam.rotation * Quaternion.Euler(16f, -16f, 14f);

            // --- LEFT HAND: firmly wrapped on LeftHandGrip + articulated index & middle brake fingers ---
            Transform leftGrip = scooterRig.LeftHandGrip;
            Quaternion leftGripRot = leftGrip.rotation * Quaternion.Euler(4f, 5f, -5f);
            Vector3 leftHandPos = Vector3.Lerp(leftWaistPos, leftGrip.position, blend) + mountArcLift;
            Quaternion leftHandRot = Quaternion.Slerp(leftWaistRot, leftGripRot, blend);
            _leftArm.HandRoot.SetPositionAndRotation(leftHandPos, leftHandRot);

            // Ring & pinky tightly grip bar; index & middle poise on brake lever and curl smoothly when braking
            float gripThumb = Mathf.Lerp(0.25f, 0.92f, blend);
            float outerCurl = Mathf.Lerp(0.32f, 0.98f, blend);
            float brakeFingerReach = Mathf.Lerp(0.30f, 0.18f + _smoothedBrake * 0.72f, blend);
            SetHandFingerCurls(_leftArm, gripThumb, brakeFingerReach, brakeFingerReach + 0.03f, outerCurl, outerCurl);
            // Slight upward poise on index/middle so they visually rest across the front brake lever
            if (blend > 0.25f)
            {
                float poiseLift = (1f - _smoothedBrake) * -22f * blend;
                ApplyFingerPitchOffset(_leftArm.Index, poiseLift, -8f * blend);
                ApplyFingerPitchOffset(_leftArm.Middle, poiseLift, -8f * blend);
            }

            SolveTwoBoneArmIK(_leftArm, leftShoulder, _leftArm.WristAttachPoint.position, leftPole);

            // --- RIGHT HAND: firmly wrapped on RightHandGrip + visible 34-deg backward throttle twist ---
            Transform rightGrip = scooterRig.RightHandGrip;
            Quaternion throttleTwist = Quaternion.Euler(-_smoothedThrottle * 34f, 0f, 0f);
            Quaternion rightGripRot = rightGrip.rotation * throttleTwist * Quaternion.Euler(4f, -5f, 5f);
            Vector3 rightHandPos = Vector3.Lerp(rightWaistPos, rightGrip.position, blend) + mountArcLift;
            Quaternion rightHandRot = Quaternion.Slerp(rightWaistRot, rightGripRot, blend);
            _rightArm.HandRoot.SetPositionAndRotation(rightHandPos, rightHandRot);

            float rightCurl = Mathf.Lerp(0.32f, 0.96f, blend);
            SetHandFingerCurls(_rightArm, gripThumb, rightCurl, rightCurl, rightCurl + 0.02f, rightCurl + 0.02f);

            SolveTwoBoneArmIK(_rightArm, rightShoulder, _rightArm.WristAttachPoint.position, rightPole);
        }

        /// <summary>
        /// "Dắt xe" Push Scooter Pose: both sculpted hands reach forward onto the scooter's LeftHandGrip
        /// and RightHandGrip from a slightly elevated standing-beside-bike angle with subtle walking step bob.
        /// </summary>
        public void SetPushingScooterPose(ScooterRigRefs scooterRig, float steer, float walkSpeed01, float time)
        {
            EnsureBuilt();
            Transform cam = ResolveCameraTransform();
            if (cam == null || _armsRoot == null)
            {
                return;
            }

            if (IsPlayingActionAnimation)
            {
                if (IsHelmetActionAnim(ActiveActionAnim))
                {
                    if (UpdateActionAnimation(Time.deltaTime))
                    {
                        return;
                    }
                }
                else
                {
                    StopActionAnimation();
                }
            }

            ApplyActionPropVisibility(FirstPersonActionAnimType.None);

            if (!_armsRoot.gameObject.activeSelf)
            {
                _armsRoot.gameObject.SetActive(true);
            }

            float speed = Mathf.Clamp01(walkSpeed01);
            float walkCycle = time * 6.8f;
            float stepBobY = Mathf.Abs(Mathf.Sin(walkCycle)) * 0.018f * speed + Mathf.Sin(time * 2.0f) * 0.004f;
            float stepSwayX = Mathf.Cos(walkCycle) * 0.010f * speed;
            float clampedSteer = Mathf.Clamp(steer, -1f, 1f);

            // Slightly leaning toward the right (beside the bike) with gentle walking bob on shoulders
            Vector3 leftShoulder = cam.TransformPoint(new Vector3(-0.22f + stepSwayX, -0.25f + stepBobY, 0.02f));
            Vector3 rightShoulder = cam.TransformPoint(new Vector3(0.28f + stepSwayX, -0.24f + stepBobY, 0.09f));
            Vector3 leftPole = cam.TransformPoint(new Vector3(-0.50f, -0.42f, 0.22f));
            Vector3 rightPole = cam.TransformPoint(new Vector3(0.58f, -0.40f, 0.24f));

            if (scooterRig != null && scooterRig.LeftHandGrip != null && scooterRig.RightHandGrip != null)
            {
                Transform leftGrip = scooterRig.LeftHandGrip;
                Transform rightGrip = scooterRig.RightHandGrip;

                // Standing slightly above and to the left of the handlebars: elevated palm angle gripping both bars
                Quaternion leftPushRot = leftGrip.rotation * Quaternion.Euler(14f, 8f, -8f);
                Quaternion rightPushRot = rightGrip.rotation * Quaternion.Euler(16f, -14f, 10f);

                Vector3 microGripBob = Vector3.up * (stepBobY * 0.18f);
                _leftArm.HandRoot.SetPositionAndRotation(leftGrip.position + microGripBob, leftPushRot);
                _rightArm.HandRoot.SetPositionAndRotation(rightGrip.position + microGripBob, rightPushRot);
            }
            else
            {
                // Fallback camera-relative pushing pose if rig grips are unavailable
                Vector3 leftFallback = cam.TransformPoint(new Vector3(-0.18f + clampedSteer * 0.05f, -0.22f + stepBobY * 0.3f, 0.48f));
                Vector3 rightFallback = cam.TransformPoint(new Vector3(0.28f + clampedSteer * 0.05f, -0.22f + stepBobY * 0.3f, 0.52f));
                _leftArm.HandRoot.SetPositionAndRotation(leftFallback, cam.rotation * Quaternion.Euler(22f, 12f, -10f));
                _rightArm.HandRoot.SetPositionAndRotation(rightFallback, cam.rotation * Quaternion.Euler(22f, -14f, 10f));
            }

            // Firm push grip around both handlebars
            SetHandFingerCurls(_leftArm, 0.88f, 0.90f, 0.94f, 0.96f, 0.96f);
            SetHandFingerCurls(_rightArm, 0.88f, 0.92f, 0.94f, 0.96f, 0.96f);

            SolveTwoBoneArmIK(_leftArm, leftShoulder, _leftArm.WristAttachPoint.position, leftPole);
            SolveTwoBoneArmIK(_rightArm, rightShoulder, _rightArm.WristAttachPoint.position, rightPole);
        }

        /// <summary>
        /// Sitting at Café Meeting Pose: both sculpted arms &amp; hands rest comfortably forward at table level
        /// (left hand resting near the coffee cup, right hand gesturing softly while pitching Goldmoon Media LED slots).
        /// </summary>
        public void SetCafeSittingPose(Transform tableSurface, float time, bool isTalking)
        {
            EnsureBuilt();
            Transform cam = ResolveCameraTransform();
            if (cam == null || _armsRoot == null)
            {
                return;
            }

            if (IsPlayingActionAnimation)
            {
                StopActionAnimation();
            }

            ApplyActionPropVisibility(FirstPersonActionAnimType.None);

            if (!_armsRoot.gameObject.activeSelf)
            {
                _armsRoot.gameObject.SetActive(true);
            }

            // Compute comfortable table-surface Y relative to camera eye height
            float localTableY = -0.33f;
            if (tableSurface != null)
            {
                float worldDeltaY = (tableSurface.position.y + 0.045f) - cam.position.y;
                localTableY = Mathf.Clamp(worldDeltaY, -0.44f, -0.22f);
            }

            float breath = Mathf.Sin(time * 1.9f) * 0.0045f;

            // LEFT HAND: rests calmly forward-left on the café table beside the coffee cup (wristwatch visible)
            float leftShiftX = Mathf.Sin(time * 0.85f) * 0.006f;
            Vector3 leftLocalPos = new Vector3(-0.21f + leftShiftX, localTableY + breath, 0.43f);
            Quaternion leftLocalRot = Quaternion.Euler(10f, 22f, -18f);
            _leftArm.HandRoot.SetPositionAndRotation(cam.TransformPoint(leftLocalPos), cam.rotation * leftLocalRot);
            SetHandFingerCurls(_leftArm, 0.28f, 0.36f, 0.40f, 0.44f, 0.48f);

            // RIGHT HAND: gestures warmly while pitching Goldmoon Media LED slots, or rests poised near proposal folder
            Vector3 rightLocalPos;
            Quaternion rightLocalRot;
            if (isTalking)
            {
                float gestureA = Mathf.Sin(time * 2.5f);
                float gestureB = Mathf.Cos(time * 1.85f);
                float liftWave = 0.5f + 0.5f * Mathf.Sin(time * 3.1f);
                rightLocalPos = new Vector3(
                    0.185f + gestureB * 0.036f,
                    localTableY + 0.055f + liftWave * 0.042f,
                    0.44f + gestureA * 0.028f);
                // Relaxed open-palm presenter gesture turning subtly inward/upward
                rightLocalRot = Quaternion.Euler(
                    8f - liftWave * 14f,
                    -26f + gestureB * 10f,
                    -34f - gestureA * 14f);
                float openCurl = 0.20f + (1f - liftWave) * 0.14f;
                SetHandFingerCurls(_rightArm, 0.22f, openCurl, openCurl + 0.04f, openCurl + 0.10f, openCurl + 0.16f);
            }
            else
            {
                float idleShift = Mathf.Cos(time * 0.9f) * 0.005f;
                rightLocalPos = new Vector3(0.20f + idleShift, localTableY + breath, 0.42f);
                rightLocalRot = Quaternion.Euler(11f, -20f, 16f);
                SetHandFingerCurls(_rightArm, 0.28f, 0.34f, 0.38f, 0.42f, 0.46f);
            }

            _rightArm.HandRoot.SetPositionAndRotation(cam.TransformPoint(rightLocalPos), cam.rotation * rightLocalRot);

            Vector3 leftShoulder = cam.TransformPoint(new Vector3(-0.26f, -0.29f, -0.05f));
            Vector3 rightShoulder = cam.TransformPoint(new Vector3(0.26f, -0.29f, -0.05f));
            Vector3 leftPole = cam.TransformPoint(new Vector3(-0.56f, -0.46f, 0.14f));
            Vector3 rightPole = cam.TransformPoint(new Vector3(0.56f, -0.46f, 0.14f));

            SolveTwoBoneArmIK(_leftArm, leftShoulder, _leftArm.WristAttachPoint.position, leftPole);
            SolveTwoBoneArmIK(_rightArm, rightShoulder, _rightArm.WristAttachPoint.position, rightPole);
        }

        /// <summary>
        /// Defensive crash/fall arms reflex: hands thrust forward/downward to brace against the asphalt,
        /// hold briefly during ground impact, then push back up off the road as the rider stands up.
        /// </summary>
        public void SetCrashPose(float crashProgress)
        {
            EnsureBuilt();
            Transform cam = ResolveCameraTransform();
            if (cam == null || _armsRoot == null)
            {
                return;
            }

            if (IsPlayingActionAnimation)
            {
                StopActionAnimation();
            }

            ApplyActionPropVisibility(FirstPersonActionAnimType.None);

            if (!_armsRoot.gameObject.activeSelf)
            {
                _armsRoot.gameObject.SetActive(true);
            }

            float p = Mathf.Clamp01(crashProgress);
            Vector3 leftLocalPos;
            Vector3 rightLocalPos;
            Quaternion leftLocalRot;
            Quaternion rightLocalRot;
            float fingerCurl;

            if (p < 0.35f)
            {
                // Phase 1: Urgent defensive brace forward & downward as rider tumbles
                float t = Mathf.SmoothStep(0f, 1f, p / 0.35f);
                float jolt = Mathf.Sin(t * Mathf.PI * 3f) * 0.015f;
                leftLocalPos = Vector3.Lerp(new Vector3(-0.24f, -0.18f, 0.38f), new Vector3(-0.17f, -0.12f + jolt, 0.44f), t);
                rightLocalPos = Vector3.Lerp(new Vector3(0.24f, -0.18f, 0.38f), new Vector3(0.17f, -0.12f - jolt, 0.44f), t);
                leftLocalRot = Quaternion.Slerp(Quaternion.Euler(-18f, 12f, -15f), Quaternion.Euler(-52f, 18f, -26f), t);
                rightLocalRot = Quaternion.Slerp(Quaternion.Euler(-18f, -12f, 15f), Quaternion.Euler(-52f, -18f, 26f), t);
                fingerCurl = Mathf.Lerp(0.45f, 0.06f, t); // Fingers splayed wide to catch fall
            }
            else if (p < 0.65f)
            {
                // Phase 2: Palms planted firmly on asphalt catching the tumble
                float t = (p - 0.35f) / 0.30f;
                float impactShake = Mathf.Sin(t * 28f) * (1f - t) * 0.012f;
                leftLocalPos = new Vector3(-0.19f + impactShake, -0.20f, 0.37f);
                rightLocalPos = new Vector3(0.19f - impactShake, -0.20f, 0.37f);
                leftLocalRot = Quaternion.Euler(-66f, 10f, -14f);
                rightLocalRot = Quaternion.Euler(-66f, -10f, 14f);
                fingerCurl = 0.08f;
            }
            else
            {
                // Phase 3: Pushing up off the asphalt back to standing posture
                float t = Mathf.SmoothStep(0f, 1f, (p - 0.65f) / 0.35f);
                float pushDip = Mathf.Sin(t * Mathf.PI) * -0.05f;
                leftLocalPos = Vector3.Lerp(new Vector3(-0.19f, -0.20f, 0.37f), new Vector3(-0.30f, -0.34f, 0.44f), t) + new Vector3(0f, pushDip, 0f);
                rightLocalPos = Vector3.Lerp(new Vector3(0.19f, -0.20f, 0.37f), new Vector3(0.30f, -0.34f, 0.44f), t) + new Vector3(0f, pushDip, 0f);
                leftLocalRot = Quaternion.Slerp(Quaternion.Euler(-66f, 10f, -14f), Quaternion.Euler(14f, 16f, -14f), t);
                rightLocalRot = Quaternion.Slerp(Quaternion.Euler(-66f, -10f, 14f), Quaternion.Euler(14f, -16f, 14f), t);
                fingerCurl = Mathf.Lerp(0.08f, 0.32f, t);
            }

            SetHandFingerCurls(_leftArm, fingerCurl, fingerCurl, fingerCurl, fingerCurl, fingerCurl);
            SetHandFingerCurls(_rightArm, fingerCurl, fingerCurl, fingerCurl, fingerCurl, fingerCurl);

            _leftArm.HandRoot.SetPositionAndRotation(cam.TransformPoint(leftLocalPos), cam.rotation * leftLocalRot);
            _rightArm.HandRoot.SetPositionAndRotation(cam.TransformPoint(rightLocalPos), cam.rotation * rightLocalRot);

            Vector3 leftShoulder = cam.TransformPoint(new Vector3(-0.27f, -0.30f, -0.06f));
            Vector3 rightShoulder = cam.TransformPoint(new Vector3(0.27f, -0.30f, -0.06f));
            Vector3 leftPole = cam.TransformPoint(new Vector3(-0.56f, -0.42f, 0.16f));
            Vector3 rightPole = cam.TransformPoint(new Vector3(0.56f, -0.42f, 0.16f));

            SolveTwoBoneArmIK(_leftArm, leftShoulder, _leftArm.WristAttachPoint.position, leftPole);
            SolveTwoBoneArmIK(_rightArm, rightShoulder, _rightArm.WristAttachPoint.position, rightPole);
        }

        private void EvaluateEatSausagePose(Transform cam, float p, float elapsed)
        {
            ApplyActionPropVisibility(FirstPersonActionAnimType.EatSausage);

            // Smooth entry (0..0.14) and exit (0.86..1.0) envelope
            float enterT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p / 0.14f));
            float exitT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - p) / 0.14f));
            float activeWeight = Mathf.Min(enterT, exitT);

            // LEFT HAND holds ceramic breakfast plate steady in lower-left/center view
            Vector3 leftRestPos = new Vector3(-0.30f, -0.34f, 0.44f);
            Quaternion leftRestRot = Quaternion.Euler(14f, 16f, -14f);
            float plateBob = Mathf.Sin(elapsed * 2.4f) * 0.005f;
            Vector3 leftHoldPos = new Vector3(-0.145f, -0.185f + plateBob, 0.43f);
            // Palm turned upward so plate rests comfortably on fingers/palm
            Quaternion leftHoldRot = Quaternion.Euler(-12f, 26f, 148f);

            Vector3 leftLocalPos = Vector3.Lerp(leftRestPos, leftHoldPos, activeWeight);
            Quaternion leftLocalRot = Quaternion.Slerp(leftRestRot, leftHoldRot, activeWeight);
            _leftArm.HandRoot.SetPositionAndRotation(cam.TransformPoint(leftLocalPos), cam.rotation * leftLocalRot);
            SetHandFingerCurls(_leftArm, 0.35f, 0.25f, 0.22f, 0.25f, 0.30f);

            // RIGHT HAND holds metal fork + sizzling golden-brown sausage for 3 rhythmic bites
            Vector3 rightRestPos = new Vector3(0.30f, -0.34f, 0.44f);
            Quaternion rightRestRot = Quaternion.Euler(14f, -16f, 14f);
            Vector3 forkReadyPos = new Vector3(0.115f, -0.155f, 0.41f);
            Quaternion forkReadyRot = Quaternion.Euler(18f, -38f, 26f);
            Vector3 forkMouthPos = new Vector3(0.025f, -0.055f, 0.255f);
            Quaternion forkMouthRot = Quaternion.Euler(36f, -62f, 18f);

            float biteLift = 0f;
            int completedBites = 0;
            if (p >= 0.14f && p <= 0.86f)
            {
                float biteWindow = (p - 0.14f) / 0.72f; // 0..1 across 3 bites
                float scaled = biteWindow * 3f;
                int biteIndex = Mathf.Clamp(Mathf.FloorToInt(scaled), 0, 2);
                float localBiteT = scaled - biteIndex;

                // Smooth lift to mouth (0..0.48), chew hold (0.48..0.62), lower back over plate (0.62..1.0)
                if (localBiteT < 0.48f)
                {
                    biteLift = Mathf.SmoothStep(0f, 1f, localBiteT / 0.48f);
                }
                else if (localBiteT < 0.62f)
                {
                    biteLift = 1f - Mathf.Sin(((localBiteT - 0.48f) / 0.14f) * Mathf.PI) * 0.08f;
                }
                else
                {
                    biteLift = Mathf.SmoothStep(1f, 0f, (localBiteT - 0.62f) / 0.38f);
                }

                completedBites = biteIndex + (localBiteT >= 0.52f ? 1 : 0);
            }
            else if (p > 0.86f)
            {
                completedBites = 3;
            }

            Vector3 rightActivePos = Vector3.Lerp(forkReadyPos, forkMouthPos, biteLift);
            Quaternion rightActiveRot = Quaternion.Slerp(forkReadyRot, forkMouthRot, biteLift);
            Vector3 rightLocalPos = Vector3.Lerp(rightRestPos, rightActivePos, activeWeight);
            Quaternion rightLocalRot = Quaternion.Slerp(rightRestRot, rightActiveRot, activeWeight);
            _rightArm.HandRoot.SetPositionAndRotation(cam.TransformPoint(rightLocalPos), cam.rotation * rightLocalRot);
            SetHandFingerCurls(_rightArm, 0.72f, 0.62f, 0.84f, 0.90f, 0.92f);

            // Shorten sausage smoothly with each bite + animate rising warm steam puffs
            if (_sausageVisual != null)
            {
                float remainFrac = completedBites >= 3 ? 0.14f : Mathf.Lerp(1.0f, 0.36f, completedBites / 2.2f);
                _sausageVisual.gameObject.SetActive(completedBites < 3 || p < 0.88f);
                _sausageVisual.localScale = new Vector3(0.025f, 0.048f * remainFrac, 0.025f);
            }

            if (_steamPuffs != null)
            {
                for (int i = 0; i < _steamPuffs.Length; i++)
                {
                    Transform puff = _steamPuffs[i];
                    if (puff == null)
                    {
                        continue;
                    }

                    float cycle = Mathf.Repeat(elapsed * 0.95f + i * 0.33f, 1f);
                    float y = 0.02f + cycle * 0.065f;
                    float x = Mathf.Sin(elapsed * 3.2f + i * 2.1f) * 0.012f;
                    float scale = Mathf.Sin(cycle * Mathf.PI) * 0.022f;
                    puff.localPosition = new Vector3(x, y, 0.135f);
                    puff.localScale = Vector3.one * Mathf.Max(0.001f, scale);
                }
            }

            Vector3 leftShoulder = cam.TransformPoint(new Vector3(-0.26f, -0.32f, -0.05f));
            Vector3 rightShoulder = cam.TransformPoint(new Vector3(0.26f, -0.32f, -0.05f));
            Vector3 leftPole = cam.TransformPoint(new Vector3(-0.54f, -0.48f, 0.16f));
            Vector3 rightPole = cam.TransformPoint(new Vector3(0.54f, -0.48f, 0.16f));
            SolveTwoBoneArmIK(_leftArm, leftShoulder, _leftArm.WristAttachPoint.position, leftPole);
            SolveTwoBoneArmIK(_rightArm, rightShoulder, _rightArm.WristAttachPoint.position, rightPole);
        }

        private void EvaluateBrushAndWashPose(Transform cam, float elapsed, float duration)
        {
            const float brushEndSec = 1.5f;
            float washDuration = Mathf.Max(0.5f, duration - brushEndSec);
            bool inBrushPhase = elapsed < brushEndSec;

            if (_plateProp != null) _plateProp.SetActive(false);
            if (_forkProp != null) _forkProp.SetActive(false);
            if (_phoBowlProp != null) _phoBowlProp.SetActive(false);
            if (_phoChopsticksProp != null) _phoChopsticksProp.SetActive(false);
            if (_helmetProp != null) _helmetProp.SetActive(false);
            if (_barbellProp != null) _barbellProp.SetActive(false);
            if (_leftDumbbellProp != null) _leftDumbbellProp.SetActive(false);
            if (_rightDumbbellProp != null) _rightDumbbellProp.SetActive(false);
            if (_pullUpBarProp != null) _pullUpBarProp.SetActive(false);
            if (_toothbrushProp != null) _toothbrushProp.SetActive(inBrushPhase);
            if (_waterSplashRoot != null) _waterSplashRoot.SetActive(!inBrushPhase);

            Vector3 leftLocalPos;
            Quaternion leftLocalRot;
            Vector3 rightLocalPos;
            Quaternion rightLocalRot;

            if (inBrushPhase)
            {
                // Phase 1 (0..1.5s): Right hand holds blue-white toothbrush & scrubs smoothly side-to-side
                float enterT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.22f));
                float exitT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((brushEndSec - elapsed) / 0.18f));
                float w = Mathf.Min(enterT, exitT);

                float scrubX = Mathf.Sin(elapsed * 19.5f) * 0.068f * w;
                float scrubY = Mathf.Cos(elapsed * 39f) * 0.008f * w;
                float scrubRoll = Mathf.Sin(elapsed * 19.5f) * 14f * w;

                leftLocalPos = new Vector3(-0.29f, -0.34f, 0.42f);
                leftLocalRot = Quaternion.Euler(14f, 16f, -14f);
                SetHandFingerCurls(_leftArm, 0.26f, 0.34f, 0.38f, 0.40f, 0.42f);

                Vector3 brushPos = new Vector3(0.095f + scrubX, -0.105f + scrubY, 0.32f);
                Quaternion brushRot = Quaternion.Euler(22f, -52f, 18f + scrubRoll);
                rightLocalPos = Vector3.Lerp(new Vector3(0.30f, -0.34f, 0.44f), brushPos, w);
                rightLocalRot = Quaternion.Slerp(Quaternion.Euler(14f, -16f, 14f), brushRot, w);
                SetHandFingerCurls(_rightArm, 0.78f, 0.74f, 0.88f, 0.92f, 0.94f);

                if (_foamPuffs != null)
                {
                    for (int i = 0; i < _foamPuffs.Length; i++)
                    {
                        Transform foam = _foamPuffs[i];
                        if (foam != null)
                        {
                            float pulse = 0.85f + 0.30f * Mathf.Sin(elapsed * 16f + i * 1.4f);
                            foam.localScale = Vector3.one * (0.013f * pulse);
                        }
                    }
                }
            }
            else
            {
                // Phase 2 (1.5..2.6s): Both hands cup together at bottom of frame and scoop water twice toward camera
                float washT = Mathf.Clamp01((elapsed - brushEndSec) / washDuration);
                float enterW = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(washT / 0.14f));
                float exitW = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - washT) / 0.14f));
                float cupWeight = Mathf.Min(enterW, exitW);

                // 2 distinct scoops across washT
                float scoopCycle = Mathf.Repeat(washT * 2f, 1f);
                float scoopUp = Mathf.Sin(scoopCycle * Mathf.PI);
                float scoopSmooth = scoopUp * scoopUp;

                Vector3 cupLowLeft = new Vector3(-0.072f, -0.255f, 0.36f);
                Vector3 cupHighLeft = new Vector3(-0.088f, -0.055f, 0.25f);
                Vector3 cupLowRight = new Vector3(0.072f, -0.255f, 0.36f);
                Vector3 cupHighRight = new Vector3(0.088f, -0.055f, 0.25f);

                // Palms cupped upward and slightly inward toward each other
                Quaternion leftCupRot = Quaternion.Slerp(Quaternion.Euler(-20f, 22f, 132f), Quaternion.Euler(-46f, 18f, 118f), scoopSmooth);
                Quaternion rightCupRot = Quaternion.Slerp(Quaternion.Euler(-20f, -22f, -132f), Quaternion.Euler(-46f, -18f, -118f), scoopSmooth);

                leftLocalPos = Vector3.Lerp(new Vector3(-0.29f, -0.34f, 0.42f), Vector3.Lerp(cupLowLeft, cupHighLeft, scoopSmooth), cupWeight);
                rightLocalPos = Vector3.Lerp(new Vector3(0.29f, -0.34f, 0.42f), Vector3.Lerp(cupLowRight, cupHighRight, scoopSmooth), cupWeight);
                leftLocalRot = Quaternion.Slerp(Quaternion.Euler(14f, 16f, -14f), leftCupRot, cupWeight);
                rightLocalRot = Quaternion.Slerp(Quaternion.Euler(14f, -16f, 14f), rightCupRot, cupWeight);

                // Cupped fingers curved softly together
                SetHandFingerCurls(_leftArm, 0.30f, 0.42f, 0.45f, 0.48f, 0.50f);
                SetHandFingerCurls(_rightArm, 0.30f, 0.42f, 0.45f, 0.48f, 0.50f);

                // Shimmering translucent blue water splash droplets arcing out at top of each scoop
                if (_waterSplashRoot != null && _waterDroplets != null)
                {
                    Vector3 splashOrigin = cam.TransformPoint(new Vector3(0f, Mathf.Lerp(-0.20f, -0.04f, scoopSmooth), Mathf.Lerp(0.35f, 0.24f, scoopSmooth)));
                    _waterSplashRoot.transform.SetPositionAndRotation(splashOrigin, cam.rotation);

                    float burst = Mathf.Clamp01((scoopCycle - 0.25f) / 0.65f);
                    bool showDrops = scoopCycle >= 0.22f && scoopCycle <= 0.92f && cupWeight > 0.2f;
                    for (int i = 0; i < _waterDroplets.Length; i++)
                    {
                        Transform drop = _waterDroplets[i];
                        if (drop == null)
                        {
                            continue;
                        }

                        drop.gameObject.SetActive(showDrops);
                        if (!showDrops)
                        {
                            continue;
                        }

                        Vector3 dir = _waterDropDirs[i];
                        float gravityArc = -0.14f * burst * burst;
                        drop.localPosition = dir * (burst * 0.14f) + new Vector3(0f, gravityArc, 0f);
                        float dropScale = Mathf.Sin(burst * Mathf.PI) * (0.011f + (i % 3) * 0.003f);
                        drop.localScale = new Vector3(dropScale * 0.85f, dropScale * 1.25f, dropScale * 0.85f);
                    }
                }
            }

            _leftArm.HandRoot.SetPositionAndRotation(cam.TransformPoint(leftLocalPos), cam.rotation * leftLocalRot);
            _rightArm.HandRoot.SetPositionAndRotation(cam.TransformPoint(rightLocalPos), cam.rotation * rightLocalRot);

            Vector3 leftShoulder = cam.TransformPoint(new Vector3(-0.26f, -0.32f, -0.05f));
            Vector3 rightShoulder = cam.TransformPoint(new Vector3(0.26f, -0.32f, -0.05f));
            Vector3 leftPole = cam.TransformPoint(new Vector3(-0.54f, -0.48f, 0.16f));
            Vector3 rightPole = cam.TransformPoint(new Vector3(0.54f, -0.48f, 0.16f));
            SolveTwoBoneArmIK(_leftArm, leftShoulder, _leftArm.WristAttachPoint.position, leftPole);
            SolveTwoBoneArmIK(_rightArm, rightShoulder, _rightArm.WristAttachPoint.position, rightPole);
        }

        private void EvaluateEatPhoPose(Transform cam, float p, float elapsed)
        {
            ApplyActionPropVisibility(FirstPersonActionAnimType.EatPho);

            // Smooth entry (0..0.12) and exit (0.88..1.0) envelope over ~2.8s
            float enterT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p / 0.12f));
            float exitT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - p) / 0.12f));
            float activeWeight = Mathf.Min(enterT, exitT);

            // LEFT HAND cradles steaming white ceramic Hanoi Phở bowl in lower-left/center view
            Vector3 leftRestPos = new Vector3(-0.30f, -0.34f, 0.44f);
            Quaternion leftRestRot = Quaternion.Euler(14f, 16f, -14f);
            float bowlBob = Mathf.Sin(elapsed * 2.2f) * 0.004f;
            Vector3 leftHoldPos = new Vector3(-0.135f, -0.180f + bowlBob, 0.42f);
            Quaternion leftHoldRot = Quaternion.Euler(-10f, 24f, 148f);

            Vector3 leftLocalPos = Vector3.Lerp(leftRestPos, leftHoldPos, activeWeight);
            Quaternion leftLocalRot = Quaternion.Slerp(leftRestRot, leftHoldRot, activeWeight);
            _leftArm.HandRoot.SetPositionAndRotation(cam.TransformPoint(leftLocalPos), cam.rotation * leftLocalRot);
            SetHandFingerCurls(_leftArm, 0.34f, 0.32f, 0.30f, 0.34f, 0.38f);

            // RIGHT HAND holds wooden chopsticks with 3 rhythmic dip-and-lift Phở noodle + beef bites
            Vector3 rightRestPos = new Vector3(0.30f, -0.34f, 0.44f);
            Quaternion rightRestRot = Quaternion.Euler(14f, -16f, 14f);
            Vector3 chopDipPos = new Vector3(0.055f, -0.145f, 0.405f);
            Quaternion chopDipRot = Quaternion.Euler(28f, -54f, 20f);
            Vector3 chopLiftPos = new Vector3(0.095f, -0.090f, 0.355f);
            Quaternion chopLiftRot = Quaternion.Euler(18f, -44f, 24f);
            Vector3 chopMouthPos = new Vector3(0.022f, -0.048f, 0.245f);
            Quaternion chopMouthRot = Quaternion.Euler(32f, -64f, 16f);

            Vector3 rightActivePos = chopLiftPos;
            Quaternion rightActiveRot = chopLiftRot;
            float pinchAngle = 0f;
            bool showBite = false;

            if (p >= 0.12f && p <= 0.88f)
            {
                float biteWindow = (p - 0.12f) / 0.76f; // 0..1 across 3 bites
                float scaled = biteWindow * 3f;
                int biteIndex = Mathf.Clamp(Mathf.FloorToInt(scaled), 0, 2);
                float t = scaled - biteIndex;

                if (t < 0.26f)
                {
                    // Dip chopsticks down into the steaming bowl and pinch noodles + rare beef
                    float k = Mathf.SmoothStep(0f, 1f, t / 0.26f);
                    rightActivePos = Vector3.Lerp(chopLiftPos, chopDipPos, k);
                    rightActiveRot = Quaternion.Slerp(chopLiftRot, chopDipRot, k);
                    pinchAngle = Mathf.Lerp(5.5f, 0f, k); // Open tips then close on noodles
                    showBite = t > 0.18f;
                }
                else if (t < 0.62f)
                {
                    // Smooth arc lifting pho noodles + beef slice out of bowl toward mouth
                    float k = Mathf.SmoothStep(0f, 1f, (t - 0.26f) / 0.36f);
                    Vector3 arcLift = Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.042f);
                    rightActivePos = Vector3.Lerp(chopDipPos, chopMouthPos, k) + arcLift;
                    rightActiveRot = Quaternion.Slerp(chopDipRot, chopMouthRot, k);
                    pinchAngle = 0f;
                    showBite = true;
                }
                else if (t < 0.76f)
                {
                    // Bite / slurp hold near mouth
                    float k = (t - 0.62f) / 0.14f;
                    float slurpMicro = Mathf.Sin(k * Mathf.PI) * 0.012f;
                    rightActivePos = chopMouthPos + new Vector3(0f, -slurpMicro, slurpMicro * 0.5f);
                    rightActiveRot = chopMouthRot;
                    pinchAngle = Mathf.Lerp(0f, 3.5f, k);
                    showBite = k < 0.45f;
                }
                else
                {
                    // Return gracefully over bowl for next dip
                    float k = Mathf.SmoothStep(0f, 1f, (t - 0.76f) / 0.24f);
                    rightActivePos = Vector3.Lerp(chopMouthPos, chopLiftPos, k);
                    rightActiveRot = Quaternion.Slerp(chopMouthRot, chopLiftRot, k);
                    pinchAngle = 4.5f;
                    showBite = false;
                }
            }

            Vector3 rightLocalPos = Vector3.Lerp(rightRestPos, rightActivePos, activeWeight);
            Quaternion rightLocalRot = Quaternion.Slerp(rightRestRot, rightActiveRot, activeWeight);
            _rightArm.HandRoot.SetPositionAndRotation(cam.TransformPoint(rightLocalPos), cam.rotation * rightLocalRot);
            SetHandFingerCurls(_rightArm, 0.66f, 0.54f, 0.74f, 0.86f, 0.90f);

            if (_phoUpperChopstick != null)
            {
                _phoUpperChopstick.localRotation = _phoUpperChopstickBaseRot * Quaternion.Euler(-pinchAngle, 0f, 0f);
            }

            if (_phoBiteVisual != null && _phoBiteVisual.activeSelf != showBite)
            {
                _phoBiteVisual.SetActive(showBite);
            }

            // Animate rising wisps of hot Hanoi Phở steam above the ceramic bowl
            if (_phoSteamPuffs != null)
            {
                for (int i = 0; i < _phoSteamPuffs.Length; i++)
                {
                    Transform puff = _phoSteamPuffs[i];
                    if (puff == null)
                    {
                        continue;
                    }

                    float cycle = Mathf.Repeat(elapsed * 0.85f + i * 0.25f, 1f);
                    float y = 0.085f + cycle * 0.095f;
                    float x = Mathf.Sin(elapsed * 2.6f + i * 1.9f) * 0.022f;
                    float z = Mathf.Cos(elapsed * 2.1f + i * 1.3f) * 0.018f;
                    float scale = Mathf.Sin(cycle * Mathf.PI) * 0.026f;
                    puff.localPosition = new Vector3(x, y, z);
                    puff.localScale = Vector3.one * Mathf.Max(0.001f, scale);
                }
            }

            Vector3 leftShoulder = cam.TransformPoint(new Vector3(-0.26f, -0.32f, -0.05f));
            Vector3 rightShoulder = cam.TransformPoint(new Vector3(0.26f, -0.32f, -0.05f));
            Vector3 leftPole = cam.TransformPoint(new Vector3(-0.54f, -0.48f, 0.16f));
            Vector3 rightPole = cam.TransformPoint(new Vector3(0.54f, -0.48f, 0.16f));
            SolveTwoBoneArmIK(_leftArm, leftShoulder, _leftArm.WristAttachPoint.position, leftPole);
            SolveTwoBoneArmIK(_rightArm, rightShoulder, _rightArm.WristAttachPoint.position, rightPole);
        }

        private static bool IsHelmetActionAnim(FirstPersonActionAnimType animType)
        {
            return animType == FirstPersonActionAnimType.PutOnHelmet ||
                   animType == FirstPersonActionAnimType.TakeOffHelmet;
        }

        private static Vector3 EvalQuadraticBezier(Vector3 p0, Vector3 p1, Vector3 p2, float t)
        {
            float u = 1f - t;
            return (u * u) * p0 + (2f * u * t) * p1 + (t * t) * p2;
        }

        /// <summary>
        /// PutOnHelmet (~1.15s): Both sculpted hands grip left &amp; right sides of the Honda/Hanoi half-face helmet,
        /// raise it smoothly from chest level up &amp; back onto the camera/head, then right hand taps the clear visor down!
        /// </summary>
        private void EvaluatePutOnHelmetPose(Transform cam, float p)
        {
            ApplyActionPropVisibility(FirstPersonActionAnimType.PutOnHelmet);

            Vector3 leftRestLocal = new Vector3(-0.30f, -0.34f, 0.44f);
            Quaternion leftRestRot = Quaternion.Euler(14f, 16f, -14f);
            Vector3 rightRestLocal = new Vector3(0.30f, -0.34f, 0.44f);
            Quaternion rightRestRot = Quaternion.Euler(14f, -16f, 14f);

            Vector3 helmetLocalPos;
            Quaternion helmetLocalRot;
            float visorAngleDeg = -44f; // Raised open while putting helmet on
            bool showShell = true;
            bool showVisor = true;

            Vector3 leftHandWorld;
            Quaternion leftHandWorldRot;
            Vector3 rightHandWorld;
            Quaternion rightHandWorldRot;

            if (p < 0.24f)
            {
                // Phase 1: Raise helmet up into chest-level view with both hands gripping left & right rims
                float t = Mathf.SmoothStep(0f, 1f, p / 0.24f);
                helmetLocalPos = Vector3.Lerp(new Vector3(0f, -0.36f, 0.39f), new Vector3(0f, -0.10f, 0.39f), t);
                helmetLocalRot = Quaternion.Slerp(Quaternion.Euler(-8f, 0f, 0f), Quaternion.Euler(-18f, 0f, 0f), t);

                PositionHelmetInCameraSpace(cam, helmetLocalPos, helmetLocalRot, visorAngleDeg, showShell, showVisor);
                ComputeHelmetSideGripPoses(cam, out leftHandWorld, out leftHandWorldRot, out rightHandWorld, out rightHandWorldRot);

                SetHandFingerCurls(_leftArm, 0.72f, 0.66f, 0.68f, 0.72f, 0.74f);
                SetHandFingerCurls(_rightArm, 0.72f, 0.66f, 0.68f, 0.72f, 0.74f);
            }
            else if (p < 0.62f)
            {
                // Phase 2: Smooth overhead arc placing the half-face helmet up & back onto the rider's head
                float t = Mathf.SmoothStep(0f, 1f, (p - 0.24f) / 0.38f);
                helmetLocalPos = EvalQuadraticBezier(
                    new Vector3(0f, -0.10f, 0.39f),
                    new Vector3(0f, 0.24f, 0.27f),
                    new Vector3(0f, 0.13f, 0.02f),
                    t);
                helmetLocalRot = Quaternion.Slerp(Quaternion.Euler(-18f, 0f, 0f), Quaternion.Euler(4f, 0f, 0f), t);
                showShell = t < 0.86f;

                PositionHelmetInCameraSpace(cam, helmetLocalPos, helmetLocalRot, visorAngleDeg, showShell, showVisor);
                ComputeHelmetSideGripPoses(cam, out leftHandWorld, out leftHandWorldRot, out rightHandWorld, out rightHandWorldRot);

                SetHandFingerCurls(_leftArm, 0.74f, 0.68f, 0.70f, 0.74f, 0.76f);
                SetHandFingerCurls(_rightArm, 0.74f, 0.68f, 0.70f, 0.74f, 0.76f);
            }
            else if (p < 0.88f)
            {
                // Phase 3: Helmet is seated on head — left hand lowers cleanly while right hand taps the clear visor down!
                float t = Mathf.SmoothStep(0f, 1f, (p - 0.62f) / 0.26f);
                showShell = false;
                showVisor = true;

                // Visor sweeps crisply from raised (-44 deg) down to closed (+2 deg) under right hand tap
                float visorTapT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.18f) / 0.64f));
                visorAngleDeg = Mathf.Lerp(-44f, 2f, visorTapT);
                PositionHelmetInCameraSpace(cam, new Vector3(0f, 0.095f, 0.045f), Quaternion.Euler(4f, 0f, 0f), visorAngleDeg, showShell, showVisor);

                // Left hand relaxes smoothly back down
                Vector3 leftStart = new Vector3(-0.145f, 0.110f, 0.21f);
                Vector3 leftPos = Vector3.Lerp(leftStart, leftRestLocal, t);
                Quaternion leftRot = Quaternion.Slerp(Quaternion.Euler(-12f, 10f, 84f), leftRestRot, t);
                leftHandWorld = cam.TransformPoint(leftPos);
                leftHandWorldRot = cam.rotation * leftRot;
                SetHandFingerCurls(_leftArm, Mathf.Lerp(0.68f, 0.28f, t), Mathf.Lerp(0.64f, 0.32f, t), 0.38f, 0.40f, 0.42f);

                // Right hand catches right visor tab near brow and sweeps smoothly downward
                Vector3 rightVisorTop = new Vector3(0.140f, 0.115f, 0.245f);
                Vector3 rightVisorBottom = new Vector3(0.165f, -0.025f, 0.285f);
                Vector3 rightPos = Vector3.Lerp(rightVisorTop, rightVisorBottom, visorTapT);
                Quaternion rightRot = Quaternion.Slerp(Quaternion.Euler(-22f, -18f, -72f), Quaternion.Euler(14f, -22f, -44f), visorTapT);
                rightHandWorld = cam.TransformPoint(rightPos);
                rightHandWorldRot = cam.rotation * rightRot;
                SetHandFingerCurls(_rightArm, 0.62f, 0.50f, 0.56f, 0.72f, 0.78f);
            }
            else
            {
                // Phase 4: Clean return to rest/handlebar pose as subtle HUD visor overlay takes over
                float t = Mathf.SmoothStep(0f, 1f, (p - 0.88f) / 0.12f);
                PositionHelmetInCameraSpace(cam, new Vector3(0f, 0.095f, 0.045f), Quaternion.Euler(4f, 0f, 0f), 2f, showShell: false, showVisor: false);

                leftHandWorld = cam.TransformPoint(leftRestLocal);
                leftHandWorldRot = cam.rotation * leftRestRot;

                Vector3 rightPos = Vector3.Lerp(new Vector3(0.165f, -0.025f, 0.285f), rightRestLocal, t);
                Quaternion rightRot = Quaternion.Slerp(Quaternion.Euler(14f, -22f, -44f), rightRestRot, t);
                rightHandWorld = cam.TransformPoint(rightPos);
                rightHandWorldRot = cam.rotation * rightRot;

                SetHandFingerCurls(_leftArm, 0.26f, 0.30f, 0.34f, 0.38f, 0.40f);
                SetHandFingerCurls(_rightArm, Mathf.Lerp(0.55f, 0.26f, t), Mathf.Lerp(0.48f, 0.30f, t), 0.34f, 0.38f, 0.40f);
            }

            _leftArm.HandRoot.SetPositionAndRotation(leftHandWorld, leftHandWorldRot);
            _rightArm.HandRoot.SetPositionAndRotation(rightHandWorld, rightHandWorldRot);

            Vector3 leftShoulder = cam.TransformPoint(new Vector3(-0.26f, -0.30f, -0.05f));
            Vector3 rightShoulder = cam.TransformPoint(new Vector3(0.26f, -0.30f, -0.05f));
            Vector3 leftPole = cam.TransformPoint(new Vector3(-0.56f, -0.44f, 0.16f));
            Vector3 rightPole = cam.TransformPoint(new Vector3(0.56f, -0.44f, 0.16f));
            SolveTwoBoneArmIK(_leftArm, leftShoulder, _leftArm.WristAttachPoint.position, leftPole);
            SolveTwoBoneArmIK(_rightArm, rightShoulder, _rightArm.WristAttachPoint.position, rightPole);
        }

        /// <summary>
        /// TakeOffHelmet (~1.05s): Both hands reach up to the sides of the brow, lift the helmet off forward
        /// into clear view, and lower it smoothly out of frame.
        /// </summary>
        private void EvaluateTakeOffHelmetPose(Transform cam, float p)
        {
            ApplyActionPropVisibility(FirstPersonActionAnimType.TakeOffHelmet);

            Vector3 leftRestLocal = new Vector3(-0.30f, -0.34f, 0.44f);
            Quaternion leftRestRot = Quaternion.Euler(14f, 16f, -14f);
            Vector3 rightRestLocal = new Vector3(0.30f, -0.34f, 0.44f);
            Quaternion rightRestRot = Quaternion.Euler(14f, -16f, 14f);

            Vector3 leftHandWorld;
            Quaternion leftHandWorldRot;
            Vector3 rightHandWorld;
            Quaternion rightHandWorldRot;

            if (p < 0.22f)
            {
                // Phase 1: Both sculpted hands reach up to the temple sides of the brow to unseat the helmet
                float t = Mathf.SmoothStep(0f, 1f, p / 0.22f);
                float visorFlick = Mathf.Lerp(0f, -40f, t);
                PositionHelmetInCameraSpace(cam, new Vector3(0f, 0.135f, 0.03f), Quaternion.Euler(4f, 0f, 0f), visorFlick, showShell: false, showVisor: t < 0.85f);

                Vector3 leftReach = Vector3.Lerp(leftRestLocal, new Vector3(-0.140f, 0.115f, 0.20f), t);
                Vector3 rightReach = Vector3.Lerp(rightRestLocal, new Vector3(0.140f, 0.115f, 0.20f), t);
                leftHandWorld = cam.TransformPoint(leftReach);
                rightHandWorld = cam.TransformPoint(rightReach);
                leftHandWorldRot = cam.rotation * Quaternion.Slerp(leftRestRot, Quaternion.Euler(-14f, 10f, 86f), t);
                rightHandWorldRot = cam.rotation * Quaternion.Slerp(rightRestRot, Quaternion.Euler(-14f, -10f, -86f), t);

                float grip = Mathf.Lerp(0.30f, 0.72f, t);
                SetHandFingerCurls(_leftArm, grip, grip, grip, grip + 0.04f, grip + 0.04f);
                SetHandFingerCurls(_rightArm, grip, grip, grip, grip + 0.04f, grip + 0.04f);
            }
            else if (p < 0.68f)
            {
                // Phase 2: Lift helmet smoothly up & forward off the head into chest-level view
                float t = Mathf.SmoothStep(0f, 1f, (p - 0.22f) / 0.46f);
                Vector3 helmetLocalPos = EvalQuadraticBezier(
                    new Vector3(0f, 0.14f, 0.04f),
                    new Vector3(0f, 0.24f, 0.28f),
                    new Vector3(0f, -0.10f, 0.40f),
                    t);
                Quaternion helmetLocalRot = Quaternion.Slerp(Quaternion.Euler(4f, 0f, 0f), Quaternion.Euler(-16f, 0f, 0f), t);

                PositionHelmetInCameraSpace(cam, helmetLocalPos, helmetLocalRot, -40f, showShell: t > 0.10f, showVisor: true);
                ComputeHelmetSideGripPoses(cam, out leftHandWorld, out leftHandWorldRot, out rightHandWorld, out rightHandWorldRot);

                SetHandFingerCurls(_leftArm, 0.74f, 0.68f, 0.70f, 0.74f, 0.76f);
                SetHandFingerCurls(_rightArm, 0.74f, 0.68f, 0.70f, 0.74f, 0.76f);
            }
            else
            {
                // Phase 3: Lower helmet smoothly out of frame
                float t = Mathf.SmoothStep(0f, 1f, (p - 0.68f) / 0.32f);
                Vector3 helmetLocalPos = Vector3.Lerp(new Vector3(0f, -0.10f, 0.40f), new Vector3(0f, -0.40f, 0.41f), t);
                Quaternion helmetLocalRot = Quaternion.Slerp(Quaternion.Euler(-16f, 0f, 0f), Quaternion.Euler(-6f, 0f, 0f), t);

                PositionHelmetInCameraSpace(cam, helmetLocalPos, helmetLocalRot, -40f, showShell: true, showVisor: true);
                ComputeHelmetSideGripPoses(cam, out leftHandWorld, out leftHandWorldRot, out rightHandWorld, out rightHandWorldRot);

                float curl = Mathf.Lerp(0.72f, 0.34f, t);
                SetHandFingerCurls(_leftArm, curl, curl, curl, curl + 0.04f, curl + 0.04f);
                SetHandFingerCurls(_rightArm, curl, curl, curl, curl + 0.04f, curl + 0.04f);
            }

            _leftArm.HandRoot.SetPositionAndRotation(leftHandWorld, leftHandWorldRot);
            _rightArm.HandRoot.SetPositionAndRotation(rightHandWorld, rightHandWorldRot);

            Vector3 leftShoulder = cam.TransformPoint(new Vector3(-0.26f, -0.30f, -0.05f));
            Vector3 rightShoulder = cam.TransformPoint(new Vector3(0.26f, -0.30f, -0.05f));
            Vector3 leftPole = cam.TransformPoint(new Vector3(-0.56f, -0.44f, 0.16f));
            Vector3 rightPole = cam.TransformPoint(new Vector3(0.56f, -0.44f, 0.16f));
            SolveTwoBoneArmIK(_leftArm, leftShoulder, _leftArm.WristAttachPoint.position, leftPole);
            SolveTwoBoneArmIK(_rightArm, rightShoulder, _rightArm.WristAttachPoint.position, rightPole);
        }

        private void PositionHelmetInCameraSpace(
            Transform cam,
            Vector3 localPos,
            Quaternion localRot,
            float visorPitchDeg,
            bool showShell,
            bool showVisor)
        {
            if (_helmetProp == null)
            {
                return;
            }

            _helmetProp.transform.SetPositionAndRotation(cam.TransformPoint(localPos), cam.rotation * localRot);

            if (_helmetShellGroup != null && _helmetShellGroup.activeSelf != showShell)
            {
                _helmetShellGroup.SetActive(showShell);
            }

            if (_helmetVisorPivot != null)
            {
                if (_helmetVisorPivot.gameObject.activeSelf != showVisor)
                {
                    _helmetVisorPivot.gameObject.SetActive(showVisor);
                }

                _helmetVisorPivot.localRotation = Quaternion.Euler(visorPitchDeg, 0f, 0f);
            }
        }

        private void ComputeHelmetSideGripPoses(
            Transform cam,
            out Vector3 leftPos,
            out Quaternion leftRot,
            out Vector3 rightPos,
            out Quaternion rightRot)
        {
            if (_helmetProp != null && _helmetLeftGripAnchor != null && _helmetRightGripAnchor != null)
            {
                Quaternion hRot = _helmetProp.transform.rotation;
                leftPos = _helmetLeftGripAnchor.position;
                rightPos = _helmetRightGripAnchor.position;
                leftRot = hRot * Quaternion.Euler(-14f, 10f, 86f);
                rightRot = hRot * Quaternion.Euler(-14f, -10f, -86f);
            }
            else
            {
                leftPos = cam.TransformPoint(new Vector3(-0.14f, -0.10f, 0.38f));
                rightPos = cam.TransformPoint(new Vector3(0.14f, -0.10f, 0.38f));
                leftRot = cam.rotation * Quaternion.Euler(-14f, 10f, 86f);
                rightRot = cam.rotation * Quaternion.Euler(-14f, -10f, -86f);
            }
        }

        private static float EvaluateGymRepCurve(float t, float liftEnd, float holdEnd, float lowerEnd)
        {
            if (t < liftEnd)
            {
                return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Mathf.Max(0.01f, liftEnd)));
            }

            if (t < holdEnd)
            {
                return 1f;
            }

            if (t < lowerEnd)
            {
                return Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((t - holdEnd) / Mathf.Max(0.01f, lowerEnd - holdEnd)));
            }

            return 0f;
        }

        /// <summary>
        /// GymTreadmillRun (~3.6s): Athletic bent-elbow runner fists pumping rhythmically back &amp; forth
        /// across ~7 strides with smooth running camera bob.
        /// </summary>
        private void EvaluateGymTreadmillRunPose(Transform cam, float p, float elapsed)
        {
            ApplyActionPropVisibility(FirstPersonActionAnimType.GymTreadmillRun);

            float enterT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p / 0.10f));
            float exitT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - p) / 0.10f));
            float w = Mathf.Min(enterT, exitT);

            // ~7 full strides across 3.6s (3.6 * 3.9 / 2 ≈ 7.02)
            float stridePhase = elapsed * Mathf.PI * 3.9f;
            float pump = Mathf.Sin(stridePhase);
            float verticalArc = Mathf.Abs(Mathf.Cos(stridePhase)) * 0.018f;

            Vector3 leftRestPos = new Vector3(-0.30f, -0.34f, 0.44f);
            Quaternion leftRestRot = Quaternion.Euler(14f, 16f, -14f);
            Vector3 rightRestPos = new Vector3(0.30f, -0.34f, 0.44f);
            Quaternion rightRestRot = Quaternion.Euler(14f, -16f, 14f);

            // Bent-elbow athletic fists pumping briskly forward across lower chest and back toward ribs
            Vector3 leftRunPos = new Vector3(
                -0.235f + Mathf.Max(0f, pump) * 0.048f,
                -0.235f + pump * 0.088f + verticalArc,
                0.335f + pump * 0.125f);
            Quaternion leftRunRot = Quaternion.Euler(-28f - pump * 26f, 22f + pump * 10f, 78f);

            Vector3 rightRunPos = new Vector3(
                0.235f - Mathf.Max(0f, -pump) * 0.048f,
                -0.235f - pump * 0.088f + verticalArc,
                0.335f - pump * 0.125f);
            Quaternion rightRunRot = Quaternion.Euler(-28f + pump * 26f, -22f - pump * 10f, -78f);

            _leftArm.HandRoot.SetPositionAndRotation(
                cam.TransformPoint(Vector3.Lerp(leftRestPos, leftRunPos, w)),
                cam.rotation * Quaternion.Slerp(leftRestRot, leftRunRot, w));
            _rightArm.HandRoot.SetPositionAndRotation(
                cam.TransformPoint(Vector3.Lerp(rightRestPos, rightRunPos, w)),
                cam.rotation * Quaternion.Slerp(rightRestRot, rightRunRot, w));

            float fistThumb = Mathf.Lerp(0.24f, 0.78f, w);
            float fistCurl = Mathf.Lerp(0.32f, 0.92f, w);
            SetHandFingerCurls(_leftArm, fistThumb, fistCurl - 0.04f, fistCurl, fistCurl + 0.02f, fistCurl + 0.04f);
            SetHandFingerCurls(_rightArm, fistThumb, fistCurl - 0.04f, fistCurl, fistCurl + 0.02f, fistCurl + 0.04f);

            Vector3 leftShoulder = cam.TransformPoint(new Vector3(-0.26f, -0.31f, -0.05f));
            Vector3 rightShoulder = cam.TransformPoint(new Vector3(0.26f, -0.31f, -0.05f));
            Vector3 leftPole = cam.TransformPoint(new Vector3(-0.46f, -0.54f, 0.06f - pump * 0.06f));
            Vector3 rightPole = cam.TransformPoint(new Vector3(0.46f, -0.54f, 0.06f + pump * 0.06f));
            SolveTwoBoneArmIK(_leftArm, leftShoulder, _leftArm.WristAttachPoint.position, leftPole);
            SolveTwoBoneArmIK(_rightArm, rightShoulder, _rightArm.WristAttachPoint.position, rightPole);

            // Smooth cardio running camera bob & subtle athletic forward focus
            _gymCamVerticalOffset = (Mathf.Abs(pump) * 0.044f - 0.012f) * w;
            _gymCamPitchOffset = (2.4f + Mathf.Sin(stridePhase * 2f) * 0.9f) * w;
        }

        /// <summary>
        /// GymBenchPress (~3.8s): Both hands grip the chrome Olympic barbell wide with twin red + charcoal
        /// rubber bumper plates, smoothly lowering to chest and pressing powerfully upward across 3 full reps.
        /// </summary>
        private void EvaluateGymBenchPressPose(Transform cam, float p, float elapsed)
        {
            ApplyActionPropVisibility(FirstPersonActionAnimType.GymBenchPress);

            float enterT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p / 0.12f));
            float exitT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - p) / 0.12f));
            float w = Mathf.Min(enterT, exitT);

            float pressHeight = 1f; // 1 = top lockout, 0 = chest touch
            float effortShake = 0f;
            if (p >= 0.12f && p <= 0.88f)
            {
                float repWindow = (p - 0.12f) / 0.76f;
                float scaled = repWindow * 3f; // 3 full reps
                int repIdx = Mathf.Clamp(Mathf.FloorToInt(scaled), 0, 2);
                float t = scaled - repIdx;

                if (t < 0.42f)
                {
                    // Controlled eccentric descent to chest
                    pressHeight = Mathf.SmoothStep(1f, 0f, t / 0.42f);
                }
                else if (t < 0.52f)
                {
                    // Chest touch brace
                    pressHeight = 0f;
                    effortShake = Mathf.Sin(elapsed * 42f) * 0.0025f;
                }
                else if (t < 0.88f)
                {
                    // Powerful concentric press with realistic mid-rep effort cadence (harder on rep 3!)
                    float u = (t - 0.52f) / 0.36f;
                    float stickingDip = Mathf.Sin(u * Mathf.PI) * (0.045f + repIdx * 0.022f);
                    pressHeight = Mathf.Clamp01(Mathf.SmoothStep(0f, 1f, u) - stickingDip);
                    effortShake = Mathf.Sin(elapsed * 48f) * Mathf.Sin(u * Mathf.PI) * (0.0025f + repIdx * 0.0012f);
                }
                else
                {
                    pressHeight = 1f;
                }
            }

            Vector3 barEnterPos = new Vector3(0f, -0.34f, 0.38f);
            Vector3 barLowPos = new Vector3(0f, -0.105f, 0.345f);
            Vector3 barHighPos = new Vector3(0f, 0.145f, 0.485f);
            Vector3 barActivePos = Vector3.Lerp(barLowPos, barHighPos, pressHeight) + new Vector3(effortShake, effortShake * 0.5f, 0f);
            Vector3 barLocalPos = Vector3.Lerp(barEnterPos, barActivePos, w);
            Quaternion barLocalRot = Quaternion.Euler(0f, 0f, effortShake * 240f);

            if (_barbellProp != null)
            {
                _barbellProp.transform.SetPositionAndRotation(cam.TransformPoint(barLocalPos), cam.rotation * barLocalRot);
            }

            Vector3 leftRestPos = cam.TransformPoint(new Vector3(-0.30f, -0.34f, 0.44f));
            Quaternion leftRestRot = cam.rotation * Quaternion.Euler(14f, 16f, -14f);
            Vector3 rightRestPos = cam.TransformPoint(new Vector3(0.30f, -0.34f, 0.44f));
            Quaternion rightRestRot = cam.rotation * Quaternion.Euler(14f, -16f, 14f);

            Vector3 leftGripPos = _barbellLeftGripAnchor != null
                ? _barbellLeftGripAnchor.position
                : cam.TransformPoint(barLocalPos + new Vector3(-0.29f, 0f, 0f));
            Vector3 rightGripPos = _barbellRightGripAnchor != null
                ? _barbellRightGripAnchor.position
                : cam.TransformPoint(barLocalPos + new Vector3(0.29f, 0f, 0f));

            // Pronated overhand grip: thumbs inward toward center, palms supporting/pushing bar upward
            Quaternion barRot = _barbellProp != null ? _barbellProp.transform.rotation : cam.rotation;
            Quaternion leftGripRot = barRot * Quaternion.Euler(-72f, 4f, -4f);
            Quaternion rightGripRot = barRot * Quaternion.Euler(-72f, -4f, 4f);

            _leftArm.HandRoot.SetPositionAndRotation(
                Vector3.Lerp(leftRestPos, leftGripPos, w),
                Quaternion.Slerp(leftRestRot, leftGripRot, w));
            _rightArm.HandRoot.SetPositionAndRotation(
                Vector3.Lerp(rightRestPos, rightGripPos, w),
                Quaternion.Slerp(rightRestRot, rightGripRot, w));

            float gripThumb = Mathf.Lerp(0.24f, 0.90f, w);
            float gripCurl = Mathf.Lerp(0.32f, 0.95f, w);
            SetHandFingerCurls(_leftArm, gripThumb, gripCurl, gripCurl, gripCurl + 0.02f, gripCurl + 0.02f);
            SetHandFingerCurls(_rightArm, gripThumb, gripCurl, gripCurl, gripCurl + 0.02f, gripCurl + 0.02f);

            Vector3 leftShoulder = cam.TransformPoint(new Vector3(-0.27f, -0.29f, -0.05f));
            Vector3 rightShoulder = cam.TransformPoint(new Vector3(0.27f, -0.29f, -0.05f));
            Vector3 leftPole = cam.TransformPoint(new Vector3(-0.62f, -0.44f, 0.14f));
            Vector3 rightPole = cam.TransformPoint(new Vector3(0.62f, -0.44f, 0.14f));
            SolveTwoBoneArmIK(_leftArm, leftShoulder, _leftArm.WristAttachPoint.position, leftPole);
            SolveTwoBoneArmIK(_rightArm, rightShoulder, _rightArm.WristAttachPoint.position, rightPole);

            // Slight upward gaze & bench settle while pressing barbell overhead
            _gymCamVerticalOffset = (-0.065f + pressHeight * 0.012f) * w;
            _gymCamPitchOffset = (-12.5f + (1f - pressHeight) * 3.5f) * w;
        }

        /// <summary>
        /// GymDumbbellCurl (~3.6s): Both hands hold matte-black hex dumbbells with chrome handles, executing
        /// 4 rhythmic alternating + synchronized dual bicep curls smoothly up toward shoulders and lowering under control.
        /// </summary>
        private void EvaluateGymDumbbellCurlPose(Transform cam, float p, float elapsed)
        {
            ApplyActionPropVisibility(FirstPersonActionAnimType.GymDumbbellCurl);

            float enterT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p / 0.10f));
            float exitT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - p) / 0.10f));
            float w = Mathf.Min(enterT, exitT);

            float leftCurl = 0f;
            float rightCurl = 0f;
            if (p >= 0.10f && p <= 0.90f)
            {
                float curlWindow = (p - 0.10f) / 0.80f;
                float scaled = curlWindow * 4f; // 4 rhythmic curl reps (2 alternating + 2 powerful dual)
                int repIdx = Mathf.Clamp(Mathf.FloorToInt(scaled), 0, 3);
                float t = scaled - repIdx;
                float repVal = EvaluateGymRepCurve(t, liftEnd: 0.42f, holdEnd: 0.56f, lowerEnd: 0.96f);

                if (repIdx == 0)
                {
                    leftCurl = repVal;
                    rightCurl = 0.08f + Mathf.Sin(t * Mathf.PI) * 0.05f;
                }
                else if (repIdx == 1)
                {
                    leftCurl = 0.08f + Mathf.Sin(t * Mathf.PI) * 0.05f;
                    rightCurl = repVal;
                }
                else
                {
                    // Reps 3 & 4: synchronized dual bicep curls!
                    leftCurl = repVal;
                    rightCurl = repVal;
                }
            }

            Vector3 leftRestPos = new Vector3(-0.30f, -0.34f, 0.44f);
            Quaternion leftRestRot = Quaternion.Euler(14f, 16f, -14f);
            Vector3 rightRestPos = new Vector3(0.30f, -0.34f, 0.44f);
            Quaternion rightRestRot = Quaternion.Euler(14f, -16f, 14f);

            // Supinating curl path: neutral hammer start low -> supinated palm-up peak near shoulder
            Vector3 leftLowPos = new Vector3(-0.235f, -0.320f, 0.375f);
            Vector3 leftHighPos = new Vector3(-0.175f, -0.068f, 0.305f);
            Quaternion leftLowRot = Quaternion.Euler(14f, 12f, 84f);
            Quaternion leftHighRot = Quaternion.Euler(-22f, 18f, 162f);

            Vector3 rightLowPos = new Vector3(0.235f, -0.320f, 0.375f);
            Vector3 rightHighPos = new Vector3(0.175f, -0.068f, 0.305f);
            Quaternion rightLowRot = Quaternion.Euler(14f, -12f, -84f);
            Quaternion rightHighRot = Quaternion.Euler(-22f, -18f, -162f);

            Vector3 leftArc = new Vector3(0f, 0f, Mathf.Sin(leftCurl * Mathf.PI) * 0.055f);
            Vector3 rightArc = new Vector3(0f, 0f, Mathf.Sin(rightCurl * Mathf.PI) * 0.055f);

            Vector3 leftActivePos = Vector3.Lerp(leftLowPos, leftHighPos, leftCurl) + leftArc;
            Quaternion leftActiveRot = Quaternion.Slerp(leftLowRot, leftHighRot, leftCurl);
            Vector3 rightActivePos = Vector3.Lerp(rightLowPos, rightHighPos, rightCurl) + rightArc;
            Quaternion rightActiveRot = Quaternion.Slerp(rightLowRot, rightHighRot, rightCurl);

            _leftArm.HandRoot.SetPositionAndRotation(
                cam.TransformPoint(Vector3.Lerp(leftRestPos, leftActivePos, w)),
                cam.rotation * Quaternion.Slerp(leftRestRot, leftActiveRot, w));
            _rightArm.HandRoot.SetPositionAndRotation(
                cam.TransformPoint(Vector3.Lerp(rightRestPos, rightActivePos, w)),
                cam.rotation * Quaternion.Slerp(rightRestRot, rightActiveRot, w));

            float gripThumb = Mathf.Lerp(0.24f, 0.90f, w);
            float gripCurl = Mathf.Lerp(0.32f, 0.95f, w);
            SetHandFingerCurls(_leftArm, gripThumb, gripCurl, gripCurl, gripCurl + 0.02f, gripCurl + 0.02f);
            SetHandFingerCurls(_rightArm, gripThumb, gripCurl, gripCurl, gripCurl + 0.02f, gripCurl + 0.02f);

            // Tucked elbows beside ribs for crisp strict bicep curl mechanics
            Vector3 leftShoulder = cam.TransformPoint(new Vector3(-0.26f, -0.31f, -0.05f));
            Vector3 rightShoulder = cam.TransformPoint(new Vector3(0.26f, -0.31f, -0.05f));
            Vector3 leftPole = cam.TransformPoint(new Vector3(-0.42f, -0.56f, 0.14f));
            Vector3 rightPole = cam.TransformPoint(new Vector3(0.42f, -0.56f, 0.14f));
            SolveTwoBoneArmIK(_leftArm, leftShoulder, _leftArm.WristAttachPoint.position, leftPole);
            SolveTwoBoneArmIK(_rightArm, rightShoulder, _rightArm.WristAttachPoint.position, rightPole);

            float curlPeak = Mathf.Max(leftCurl, rightCurl);
            float microBreath = Mathf.Sin(elapsed * 2.4f) * 0.003f;
            _gymCamVerticalOffset = (curlPeak * 0.014f - 0.006f + microBreath) * w;
            _gymCamPitchOffset = (4.0f - curlPeak * 2.2f) * w;
        }

        /// <summary>
        /// GymPullUp (~3.8s): Both hands reach overhead gripping the knurled dark-steel pull-up bar firmly
        /// as arms pull down relative to shoulders across 3 solid reps synced with camera vertical lift.
        /// </summary>
        private void EvaluateGymPullUpPose(Transform cam, float p, float elapsed)
        {
            ApplyActionPropVisibility(FirstPersonActionAnimType.GymPullUp);

            float enterT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p / 0.12f));
            float exitT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - p) / 0.12f));
            float w = Mathf.Min(enterT, exitT);

            float pullHeight = 0f; // 0 = dead hang below bar, 1 = chin over bar
            float pullTremor = 0f;
            if (p >= 0.12f && p <= 0.88f)
            {
                float repWindow = (p - 0.12f) / 0.76f;
                float scaled = repWindow * 3f; // 3 solid reps
                int repIdx = Mathf.Clamp(Mathf.FloorToInt(scaled), 0, 2);
                float t = scaled - repIdx;

                pullHeight = EvaluateGymRepCurve(t, liftEnd: 0.46f, holdEnd: 0.58f, lowerEnd: 0.92f);
                if (t > 0.25f && t < 0.60f)
                {
                    pullTremor = Mathf.Sin(elapsed * 44f) * (0.002f + repIdx * 0.001f);
                }
            }

            // As player body & camera rise +0.28m upward, overhead bar smoothly drops from high overhead (+0.34m) to chin level (-0.02m) in camera space!
            Vector3 barHangPos = new Vector3(0f, 0.34f, 0.295f);
            Vector3 barTopPos = new Vector3(0f, -0.02f, 0.245f);
            Vector3 barLocalPos = Vector3.Lerp(barHangPos, barTopPos, pullHeight) + new Vector3(pullTremor, 0f, 0f);

            if (_pullUpBarProp != null)
            {
                _pullUpBarProp.transform.SetPositionAndRotation(cam.TransformPoint(barLocalPos), cam.rotation);
            }

            Vector3 leftRestPos = cam.TransformPoint(new Vector3(-0.30f, -0.34f, 0.44f));
            Quaternion leftRestRot = cam.rotation * Quaternion.Euler(14f, 16f, -14f);
            Vector3 rightRestPos = cam.TransformPoint(new Vector3(0.30f, -0.34f, 0.44f));
            Quaternion rightRestRot = cam.rotation * Quaternion.Euler(14f, -16f, 14f);

            Vector3 leftGripPos = _pullUpLeftGripAnchor != null
                ? _pullUpLeftGripAnchor.position
                : cam.TransformPoint(barLocalPos + new Vector3(-0.28f, 0f, 0f));
            Vector3 rightGripPos = _pullUpRightGripAnchor != null
                ? _pullUpRightGripAnchor.position
                : cam.TransformPoint(barLocalPos + new Vector3(0.28f, 0f, 0f));

            Quaternion barRot = _pullUpBarProp != null ? _pullUpBarProp.transform.rotation : cam.rotation;
            Quaternion leftGripRot = barRot * Quaternion.Euler(-52f + pullHeight * 16f, 4f, -6f);
            Quaternion rightGripRot = barRot * Quaternion.Euler(-52f + pullHeight * 16f, -4f, 6f);

            _leftArm.HandRoot.SetPositionAndRotation(
                Vector3.Lerp(leftRestPos, leftGripPos, w),
                Quaternion.Slerp(leftRestRot, leftGripRot, w));
            _rightArm.HandRoot.SetPositionAndRotation(
                Vector3.Lerp(rightRestPos, rightGripPos, w),
                Quaternion.Slerp(rightRestRot, rightGripRot, w));

            float gripThumb = Mathf.Lerp(0.24f, 0.92f, w);
            float gripCurl = Mathf.Lerp(0.32f, 0.96f, w);
            SetHandFingerCurls(_leftArm, gripThumb, gripCurl, gripCurl, gripCurl + 0.02f, gripCurl + 0.02f);
            SetHandFingerCurls(_rightArm, gripThumb, gripCurl, gripCurl, gripCurl + 0.02f, gripCurl + 0.02f);

            Vector3 leftShoulder = cam.TransformPoint(new Vector3(-0.26f, -0.28f, -0.05f));
            Vector3 rightShoulder = cam.TransformPoint(new Vector3(0.26f, -0.28f, -0.05f));
            Vector3 leftPole = cam.TransformPoint(new Vector3(-0.56f, -0.40f - pullHeight * 0.14f, 0.10f));
            Vector3 rightPole = cam.TransformPoint(new Vector3(0.56f, -0.40f - pullHeight * 0.14f, 0.10f));
            SolveTwoBoneArmIK(_leftArm, leftShoulder, _leftArm.WristAttachPoint.position, leftPole);
            SolveTwoBoneArmIK(_rightArm, rightShoulder, _rightArm.WristAttachPoint.position, rightPole);

            // Genuine body rise/fall synced with pull-up reps + upward gaze leveling out over the bar
            _gymCamVerticalOffset = pullHeight * 0.28f * w;
            _gymCamPitchOffset = (-12f + pullHeight * 10f) * w;
        }

        private void ApplyActionPropVisibility(FirstPersonActionAnimType mode)
        {
            if (_plateProp != null) _plateProp.SetActive(mode == FirstPersonActionAnimType.EatSausage);
            if (_forkProp != null) _forkProp.SetActive(mode == FirstPersonActionAnimType.EatSausage);
            if (_phoBowlProp != null) _phoBowlProp.SetActive(mode == FirstPersonActionAnimType.EatPho);
            if (_phoChopsticksProp != null) _phoChopsticksProp.SetActive(mode == FirstPersonActionAnimType.EatPho);
            if (_helmetProp != null) _helmetProp.SetActive(IsHelmetActionAnim(mode));
            if (_barbellProp != null) _barbellProp.SetActive(mode == FirstPersonActionAnimType.GymBenchPress);
            if (_leftDumbbellProp != null) _leftDumbbellProp.SetActive(mode == FirstPersonActionAnimType.GymDumbbellCurl);
            if (_rightDumbbellProp != null) _rightDumbbellProp.SetActive(mode == FirstPersonActionAnimType.GymDumbbellCurl);
            if (_pullUpBarProp != null) _pullUpBarProp.SetActive(mode == FirstPersonActionAnimType.GymPullUp);
            if (_toothbrushProp != null) _toothbrushProp.SetActive(false);
            if (_waterSplashRoot != null) _waterSplashRoot.SetActive(false);
        }

        private static void SetHandFingerCurls(ArmVisual arm, float thumb, float index, float middle, float ring, float pinky)
        {
            if (arm == null)
            {
                return;
            }

            SetThumbCurl(arm.Thumb, arm.SideSign, thumb);
            SetFingerCurl(arm.Index, index);
            SetFingerCurl(arm.Middle, middle);
            SetFingerCurl(arm.Ring, ring);
            SetFingerCurl(arm.Pinky, pinky);
        }

        private static void SetFingerCurl(FingerRig finger, float curl01)
        {
            if (finger == null)
            {
                return;
            }

            float c = Mathf.Clamp01(curl01);
            if (finger.ProximalPivot != null)
            {
                finger.ProximalPivot.localRotation = finger.ProximalBaseRot * Quaternion.Euler(c * 68f, 0f, 0f);
            }

            if (finger.DistalPivot != null)
            {
                finger.DistalPivot.localRotation = finger.DistalBaseRot * Quaternion.Euler(c * 72f, 0f, 0f);
            }
        }

        private static void SetThumbCurl(FingerRig thumb, float sideSign, float curl01)
        {
            if (thumb == null)
            {
                return;
            }

            float c = Mathf.Clamp01(curl01);
            float inward = -sideSign;
            if (thumb.ProximalPivot != null)
            {
                thumb.ProximalPivot.localRotation = thumb.ProximalBaseRot * Quaternion.Euler(c * 32f, -inward * c * 18f, inward * c * 12f);
            }

            if (thumb.DistalPivot != null)
            {
                thumb.DistalPivot.localRotation = thumb.DistalBaseRot * Quaternion.Euler(c * 46f, 0f, 0f);
            }
        }

        private static void ApplyFingerPitchOffset(FingerRig finger, float proximalDeltaX, float distalDeltaX)
        {
            if (finger == null)
            {
                return;
            }

            if (finger.ProximalPivot != null)
            {
                finger.ProximalPivot.localRotation *= Quaternion.Euler(proximalDeltaX, 0f, 0f);
            }

            if (finger.DistalPivot != null)
            {
                finger.DistalPivot.localRotation *= Quaternion.Euler(distalDeltaX, 0f, 0f);
            }
        }

        private void SolveTwoBoneArmIK(ArmVisual arm, Vector3 shoulderPos, Vector3 wristPos, Vector3 poleWorldPos)
        {
            float l1 = Mathf.Max(0.15f, upperArmLength);
            float l2 = Mathf.Max(0.15f, forearmLength);

            Vector3 toWrist = wristPos - shoulderPos;
            float dist = toWrist.magnitude;
            if (dist < 0.0001f)
            {
                return;
            }

            Vector3 dir = toWrist / dist;

            // Naturally protract shoulder forward at full steering lock so hands stay locked onto handlebar grips
            float maxReach = (l1 + l2) - 0.005f;
            if (dist > maxReach)
            {
                shoulderPos += dir * (dist - maxReach);
                toWrist = wristPos - shoulderPos;
                dist = maxReach;
            }

            float minReach = Mathf.Abs(l1 - l2) + 0.015f;
            float clampedDist = Mathf.Clamp(dist, minReach, maxReach);

            // Analytical Law of Cosines
            float cosShoulder = Mathf.Clamp((l1 * l1 + clampedDist * clampedDist - l2 * l2) / (2f * l1 * clampedDist), -1f, 1f);
            float sinShoulder = Mathf.Sqrt(Mathf.Max(0f, 1f - cosShoulder * cosShoulder));

            Vector3 toPole = poleWorldPos - shoulderPos;
            Vector3 bendDir = toPole - Vector3.Dot(toPole, dir) * dir;
            if (bendDir.sqrMagnitude < 1e-5f)
            {
                bendDir = Vector3.Cross(dir, Vector3.up);
                if (bendDir.sqrMagnitude < 1e-5f)
                {
                    bendDir = Vector3.right;
                }
            }
            bendDir.Normalize();

            Vector3 elbowPos = shoulderPos + dir * (l1 * cosShoulder) + bendDir * (l1 * sinShoulder);

            PositionBoneSegment(arm.UpperArm, shoulderPos, elbowPos, bendDir);
            PositionBoneSegment(arm.Forearm, elbowPos, wristPos, bendDir);
        }

        private static void PositionBoneSegment(Transform segment, Vector3 startPos, Vector3 endPos, Vector3 hintDir)
        {
            if (segment == null)
            {
                return;
            }

            Vector3 delta = endPos - startPos;
            float length = delta.magnitude;
            if (length < 0.0001f)
            {
                return;
            }

            Vector3 forward = delta / length;
            Vector3 up = Vector3.Cross(forward, hintDir);
            if (up.sqrMagnitude < 1e-5f)
            {
                up = Vector3.up;
            }
            else
            {
                up.Normalize();
            }

            segment.position = startPos;
            segment.rotation = Quaternion.LookRotation(forward, up);
            segment.localScale = Vector3.one;
        }

        private void EnsureBuilt()
        {
            if (_built && _armsRoot != null && _leftArm != null && _rightArm != null)
            {
                return;
            }

            Transform existing = transform.Find("FirstPersonArmsRoot");
            if (existing != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(existing.gameObject);
                }
                else
                {
                    DestroyImmediate(existing.gameObject);
                }
            }

            Material skinMat = CreateMaterial("FPS_Skin", skinColor, 0.0f, 0.24f);
            Material skinWarmMat = CreateMaterial("FPS_SkinWarm", skinWarmColor, 0.0f, 0.28f);
            Material nailMat = CreateMaterial("FPS_Nail", new Color(0.95f, 0.84f, 0.77f, 1f), 0.0f, 0.56f);
            Material sleeveMat = CreateMaterial("FPS_Sleeve", sleeveColor, 0.02f, 0.14f);
            Material cuffMat = CreateMaterial("FPS_Cuff", cuffColor, 0.03f, 0.18f);
            Material buttonMat = CreateMaterial("FPS_CuffButton", new Color(0.92f, 0.91f, 0.87f, 1f), 0.05f, 0.65f);

            Material watchStrapMat = CreateMaterial("FPS_WatchStrap", new Color(0.11f, 0.09f, 0.08f, 1f), 0.05f, 0.30f);
            Material watchSilverMat = CreateMaterial("FPS_WatchSilver", new Color(0.84f, 0.87f, 0.90f, 1f), 0.90f, 0.88f);
            Material watchDialMat = CreateMaterial("FPS_WatchDial", new Color(0.05f, 0.08f, 0.13f, 1f), 0.25f, 0.92f);
            Material watchHandMat = CreateMaterial("FPS_WatchHand", new Color(0.96f, 0.97f, 0.99f, 1f), 0.80f, 0.84f);

            GameObject rootGo = new GameObject("FirstPersonArmsRoot");
            _armsRoot = rootGo.transform;
            _armsRoot.SetParent(transform, false);
            _armsRoot.localPosition = Vector3.zero;
            _armsRoot.localRotation = Quaternion.identity;

            float l1 = Mathf.Max(0.15f, upperArmLength);
            float l2 = Mathf.Max(0.15f, forearmLength);

            _leftArm = BuildArm("LeftArm", -1f, l1, l2, _armsRoot, skinMat, skinWarmMat, nailMat, sleeveMat, cuffMat, buttonMat, watchStrapMat, watchSilverMat, watchDialMat, watchHandMat);
            _rightArm = BuildArm("RightArm", 1f, l1, l2, _armsRoot, skinMat, skinWarmMat, nailMat, sleeveMat, cuffMat, buttonMat, null, null, null, null);

            BuildActionProps();
            ApplyActionPropVisibility(FirstPersonActionAnimType.None);

            _built = true;
        }

        private ArmVisual BuildArm(
            string name,
            float sideSign,
            float l1,
            float l2,
            Transform parent,
            Material skinMat,
            Material skinWarmMat,
            Material nailMat,
            Material sleeveMat,
            Material cuffMat,
            Material buttonMat,
            Material watchStrapMat,
            Material watchSilverMat,
            Material watchDialMat,
            Material watchHandMat)
        {
            ArmVisual arm = new ArmVisual { SideSign = sideSign };
            arm.Root = CreateEmpty(name, parent, Vector3.zero, Quaternion.identity);

            // --- UPPER ARM (smooth tapered lofted sleeve along +Z) ---
            arm.UpperArm = CreateEmpty("UpperArm", arm.Root, Vector3.zero, Quaternion.identity);
            Mesh upperSleeveMesh = RegisterMesh(CreateTaperedCapsuleMesh(0.056f, 0.044f, l1, 14, 4, 0.94f));
            CreateCustomMeshPart("UpperSleeve", arm.UpperArm, Vector3.zero, Quaternion.identity, Vector3.one, upperSleeveMesh, sleeveMat);
            CreateVisualPart("ElbowJoint", PrimitiveType.Sphere, arm.UpperArm, new Vector3(0f, 0f, l1), Quaternion.identity, new Vector3(0.084f, 0.080f, 0.084f), sleeveMat);

            // --- FOREARM (tapered sleeve + warm matte shirt cuff + bare sculpted wrist + left wristwatch) ---
            arm.Forearm = CreateEmpty("Forearm", arm.Root, Vector3.zero, Quaternion.identity);
            float sleeveLen = l2 * 0.72f;
            Mesh forearmSleeveMesh = RegisterMesh(CreateTaperedCapsuleMesh(0.045f, 0.038f, sleeveLen, 14, 5, 0.90f));
            CreateCustomMeshPart("ForearmSleeve", arm.Forearm, Vector3.zero, Quaternion.identity, Vector3.one, forearmSleeveMesh, sleeveMat);

            // Tailored matte shirt cuff + pearl cuff button
            Mesh cuffMesh = RegisterMesh(CreateTaperedCapsuleMesh(0.041f, 0.039f, l2 * 0.13f, 16, 2, 0.86f));
            CreateCustomMeshPart("ShirtCuff", arm.Forearm, new Vector3(0f, 0f, l2 * 0.68f), Quaternion.identity, Vector3.one, cuffMesh, cuffMat);
            CreateVisualPart("CuffButton", PrimitiveType.Cylinder, arm.Forearm, new Vector3(0.040f, 0f, l2 * 0.75f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.011f, 0.003f, 0.011f), buttonMat);

            // Smooth tapered bare wrist skin blending seamlessly from cuff into hand
            Mesh wristMesh = RegisterMesh(CreateTaperedCapsuleMesh(0.033f, 0.0285f, l2 * 0.25f, 16, 4, 0.76f));
            CreateCustomMeshPart("BareWrist", arm.Forearm, new Vector3(0f, 0f, l2 * 0.77f), Quaternion.identity, Vector3.one, wristMesh, skinMat);

            // Slim dress wristwatch on LEFT wrist (dark dial + silver bezel + leather strap)
            if (sideSign < 0f && watchSilverMat != null)
            {
                BuildWristWatch(arm.Forearm, l2 * 0.875f, watchStrapMat, watchSilverMat, watchDialMat, watchHandMat);
            }

            // --- SCULPTED HAND (origin = handlebar grip centerline so grip locks seamlessly) ---
            arm.HandRoot = CreateEmpty("HandRoot", arm.Root, Vector3.zero, Quaternion.identity);
            arm.WristAttachPoint = CreateEmpty("WristAttachPoint", arm.HandRoot, new Vector3(0f, 0.016f, -0.078f), Quaternion.identity);

            // Sculpted curved palm body (tapered flattened oval loft — ZERO box primitives!)
            Mesh palmMesh = RegisterMesh(CreateTaperedCapsuleMesh(0.032f, 0.0425f, 0.084f, 16, 4, 0.34f));
            CreateCustomMeshPart("SculptedPalm", arm.HandRoot, new Vector3(0f, 0.021f, -0.064f), Quaternion.Euler(-7f, 0f, 0f), Vector3.one, palmMesh, skinMat);

            // Subtle anatomical wrist-to-palm bridge + fleshy palm pads (warm skin gradient)
            float inward = -sideSign;
            CreateVisualPart("WristBridge", PrimitiveType.Sphere, arm.HandRoot, new Vector3(0f, 0.017f, -0.068f), Quaternion.identity, new Vector3(0.056f, 0.036f, 0.040f), skinMat);
            CreateVisualPart("ThenarPad", PrimitiveType.Sphere, arm.HandRoot, new Vector3(inward * 0.025f, 0.012f, -0.028f), Quaternion.Euler(0f, 0f, inward * 14f), new Vector3(0.038f, 0.028f, 0.054f), skinWarmMat);
            CreateVisualPart("HypothenarPad", PrimitiveType.Sphere, arm.HandRoot, new Vector3(-inward * 0.024f, 0.015f, -0.034f), Quaternion.identity, new Vector3(0.032f, 0.025f, 0.056f), skinWarmMat);
            CreateVisualPart("DorsalArch", PrimitiveType.Sphere, arm.HandRoot, new Vector3(0f, 0.027f, -0.014f), Quaternion.identity, new Vector3(0.080f, 0.022f, 0.056f), skinMat);

            // Distinct 5 articulated fingers: Thumb + Index + Middle + Ring + Pinky (proximal + distal phalanges + nails!)
            arm.Thumb = BuildThumb(arm.HandRoot, sideSign, skinMat, skinWarmMat, nailMat);
            arm.Index = BuildFinger("Index", arm.HandRoot, new Vector3(inward * 0.029f, 0.024f, 0.019f), Quaternion.Euler(6f, inward * 4f, 0f), 0.036f, 0.032f, 0.0088f, skinMat, skinWarmMat, nailMat);
            arm.Middle = BuildFinger("Middle", arm.HandRoot, new Vector3(inward * 0.009f, 0.026f, 0.023f), Quaternion.Euler(6f, 0f, 0f), 0.040f, 0.034f, 0.0090f, skinMat, skinWarmMat, nailMat);
            arm.Ring = BuildFinger("Ring", arm.HandRoot, new Vector3(-inward * 0.011f, 0.024f, 0.020f), Quaternion.Euler(8f, -inward * 3f, 0f), 0.037f, 0.031f, 0.0084f, skinMat, skinWarmMat, nailMat);
            arm.Pinky = BuildFinger("Pinky", arm.HandRoot, new Vector3(-inward * 0.029f, 0.020f, 0.013f), Quaternion.Euler(10f, -inward * 7f, 0f), 0.030f, 0.025f, 0.0074f, skinMat, skinWarmMat, nailMat);

            return arm;
        }

        private void BuildWristWatch(
            Transform forearm,
            float zPos,
            Material strapMat,
            Material silverMat,
            Material dialMat,
            Material handMat)
        {
            // On LeftArm, SolveTwoBoneArmIK sets Forearm local +Y = Cross(forward, -X_pole) = world DOWN,
            // so rotating 180 deg around Z flips WatchCase local +Y cleanly UP toward the rider's eyes (tilted slightly inward).
            Transform watchRoot = CreateEmpty("LeftWristWatch", forearm, new Vector3(0f, 0f, zPos), Quaternion.Euler(0f, 0f, 168f));

            // Matte dark leather strap wrapping cleanly around the oval wrist
            Mesh strapMesh = RegisterMesh(CreateTaperedCapsuleMesh(0.0335f, 0.0335f, 0.020f, 18, 1, 0.77f));
            CreateCustomMeshPart("WatchStrap", watchRoot, new Vector3(0f, 0f, -0.010f), Quaternion.identity, Vector3.one, strapMesh, strapMat);

            // Watch case sitting flush on top of the wrist (+Y face)
            Transform caseRoot = CreateEmpty("WatchCase", watchRoot, new Vector3(0f, 0.027f, 0f), Quaternion.identity);
            CreateVisualPart("CaseBody", PrimitiveType.Cylinder, caseRoot, Vector3.zero, Quaternion.identity, new Vector3(0.038f, 0.0042f, 0.038f), silverMat);
            CreateVisualPart("SilverBezel", PrimitiveType.Cylinder, caseRoot, new Vector3(0f, 0.0038f, 0f), Quaternion.identity, new Vector3(0.039f, 0.0018f, 0.039f), silverMat);
            CreateVisualPart("DarkDial", PrimitiveType.Cylinder, caseRoot, new Vector3(0f, 0.0048f, 0f), Quaternion.identity, new Vector3(0.033f, 0.0010f, 0.033f), dialMat);
            CreateVisualPart("WatchCrown", PrimitiveType.Cylinder, caseRoot, new Vector3(0f, 0.001f, 0.021f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.006f, 0.003f, 0.006f), silverMat);

            // Crisp silver watch hands & center pin + 4 cardinal hour indices
            CreateVisualPart("CenterPin", PrimitiveType.Sphere, caseRoot, new Vector3(0f, 0.0060f, 0f), Quaternion.identity, new Vector3(0.0032f, 0.002f, 0.0032f), handMat);
            CreateVisualPart("HourHand", PrimitiveType.Cube, caseRoot, new Vector3(-0.0035f, 0.0058f, 0.0035f), Quaternion.Euler(0f, -45f, 0f), new Vector3(0.0016f, 0.0008f, 0.010f), handMat);
            CreateVisualPart("MinuteHand", PrimitiveType.Cube, caseRoot, new Vector3(0.0048f, 0.0059f, 0.0045f), Quaternion.Euler(0f, 42f, 0f), new Vector3(0.0012f, 0.0008f, 0.0135f), handMat);
            for (int i = 0; i < 4; i++)
            {
                float rad = i * 90f * Mathf.Deg2Rad;
                CreateVisualPart("DialTick" + i, PrimitiveType.Cube, caseRoot, new Vector3(Mathf.Sin(rad) * 0.013f, 0.0056f, Mathf.Cos(rad) * 0.013f), Quaternion.Euler(0f, i * 90f, 0f), new Vector3(0.0016f, 0.0006f, 0.0038f), silverMat);
            }
        }

        private FingerRig BuildFinger(
            string name,
            Transform handRoot,
            Vector3 knucklePos,
            Quaternion baseRot,
            float proxLen,
            float distLen,
            float baseRadius,
            Material skinMat,
            Material skinWarmMat,
            Material nailMat)
        {
            // Subtle warm-tinted knuckle dome
            CreateVisualPart(name + "Knuckle", PrimitiveType.Sphere, handRoot, knucklePos, Quaternion.identity, Vector3.one * (baseRadius * 2.18f), skinWarmMat);

            Transform proxPivot = CreateEmpty(name + "ProximalPivot", handRoot, knucklePos, baseRot);
            Mesh proxMesh = RegisterMesh(CreateTaperedCapsuleMesh(baseRadius, baseRadius * 0.86f, proxLen, 10, 2, 0.92f));
            CreateCustomMeshPart(name + "ProximalMesh", proxPivot, Vector3.zero, Quaternion.identity, Vector3.one, proxMesh, skinMat);
            CreateVisualPart(name + "MidJoint", PrimitiveType.Sphere, proxPivot, new Vector3(0f, 0f, proxLen), Quaternion.identity, Vector3.one * (baseRadius * 1.72f), skinWarmMat);

            Transform distPivot = CreateEmpty(name + "DistalPivot", proxPivot, new Vector3(0f, 0f, proxLen), Quaternion.Euler(8f, 0f, 0f));
            Mesh distMesh = RegisterMesh(CreateTaperedCapsuleMesh(baseRadius * 0.84f, baseRadius * 0.68f, distLen, 10, 2, 0.88f));
            CreateCustomMeshPart(name + "DistalMesh", distPivot, Vector3.zero, Quaternion.identity, Vector3.one, distMesh, skinWarmMat);
            CreateVisualPart(name + "Nail", PrimitiveType.Sphere, distPivot, new Vector3(0f, baseRadius * 0.56f, distLen * 0.84f), Quaternion.identity, new Vector3(baseRadius * 1.05f, baseRadius * 0.34f, distLen * 0.36f), nailMat);

            return new FingerRig
            {
                ProximalPivot = proxPivot,
                DistalPivot = distPivot,
                ProximalBaseRot = baseRot,
                DistalBaseRot = Quaternion.Euler(8f, 0f, 0f)
            };
        }

        private FingerRig BuildThumb(Transform handRoot, float sideSign, Material skinMat, Material skinWarmMat, Material nailMat)
        {
            float inward = -sideSign;
            Vector3 thumbBasePos = new Vector3(inward * 0.038f, 0.010f, -0.022f);
            Quaternion thumbBaseRot = Quaternion.Euler(26f, -inward * 26f, inward * 34f);

            Transform proxPivot = CreateEmpty("ThumbProximalPivot", handRoot, thumbBasePos, thumbBaseRot);
            Mesh proxMesh = RegisterMesh(CreateTaperedCapsuleMesh(0.0112f, 0.0096f, 0.032f, 10, 2, 0.90f));
            CreateCustomMeshPart("ThumbProximalMesh", proxPivot, Vector3.zero, Quaternion.identity, Vector3.one, proxMesh, skinMat);
            CreateVisualPart("ThumbJoint", PrimitiveType.Sphere, proxPivot, new Vector3(0f, 0f, 0.032f), Quaternion.identity, Vector3.one * 0.0195f, skinWarmMat);

            Quaternion distBaseRot = Quaternion.Euler(20f, -inward * 12f, 0f);
            Transform distPivot = CreateEmpty("ThumbDistalPivot", proxPivot, new Vector3(0f, 0f, 0.032f), distBaseRot);
            Mesh distMesh = RegisterMesh(CreateTaperedCapsuleMesh(0.0094f, 0.0076f, 0.026f, 10, 2, 0.84f));
            CreateCustomMeshPart("ThumbDistalMesh", distPivot, Vector3.zero, Quaternion.identity, Vector3.one, distMesh, skinWarmMat);
            CreateVisualPart("ThumbNail", PrimitiveType.Sphere, distPivot, new Vector3(0f, 0.0062f, 0.021f), Quaternion.identity, new Vector3(0.0115f, 0.0035f, 0.011f), nailMat);

            return new FingerRig
            {
                ProximalPivot = proxPivot,
                DistalPivot = distPivot,
                ProximalBaseRot = thumbBaseRot,
                DistalBaseRot = distBaseRot
            };
        }

        private void BuildActionProps()
        {
            // --- 1. EAT SAUSAGE PROPS: Ceramic Plate (left hand) + Metal Fork & Sizzling Sausage (right hand) ---
            Material plateMat = CreateMaterial("FPS_PlateCeramic", new Color(0.96f, 0.95f, 0.92f, 1f), 0.02f, 0.78f);
            Material plateRimMat = CreateMaterial("FPS_PlateRim", new Color(0.24f, 0.58f, 0.52f, 1f), 0.05f, 0.72f);
            Material forkMat = CreateMaterial("FPS_MetalFork", new Color(0.84f, 0.87f, 0.90f, 1f), 0.92f, 0.88f);
            Material sausageMat = CreateMaterial("FPS_Sausage", new Color(0.76f, 0.34f, 0.14f, 1f), 0.04f, 0.62f);
            Material searMat = CreateMaterial("FPS_SausageSear", new Color(0.38f, 0.14f, 0.06f, 1f), 0.02f, 0.42f);
            Material herbMat = CreateMaterial("FPS_Herb", new Color(0.24f, 0.58f, 0.22f, 1f), 0.0f, 0.30f);
            Material steamMat = CreateTransparentMaterial("FPS_SteamPuff", new Color(1f, 0.98f, 0.94f, 0.42f), 0.1f);

            // Plate sits on palm underside (since left hand flips palm-up during eating, local -Y is upward!)
            Transform plateRoot = CreateEmpty("EatSausagePlateProp", _leftArm.HandRoot, new Vector3(-0.02f, -0.028f, 0.045f), Quaternion.Euler(180f, 0f, 0f));
            CreateVisualPart("PlateRim", PrimitiveType.Cylinder, plateRoot, Vector3.zero, Quaternion.identity, new Vector3(0.205f, 0.007f, 0.205f), plateRimMat);
            CreateVisualPart("PlateBase", PrimitiveType.Cylinder, plateRoot, new Vector3(0f, 0.002f, 0f), Quaternion.identity, new Vector3(0.188f, 0.0075f, 0.188f), plateMat);
            CreateVisualPart("PlateSausageA", PrimitiveType.Capsule, plateRoot, new Vector3(-0.025f, 0.017f, 0.012f), Quaternion.Euler(0f, 24f, 90f), new Vector3(0.022f, 0.042f, 0.022f), sausageMat);
            CreateVisualPart("PlateSausageB", PrimitiveType.Capsule, plateRoot, new Vector3(0.024f, 0.017f, -0.014f), Quaternion.Euler(0f, -18f, 90f), new Vector3(0.022f, 0.040f, 0.022f), sausageMat);
            CreateVisualPart("PlateHerb", PrimitiveType.Sphere, plateRoot, new Vector3(0.032f, 0.016f, 0.028f), Quaternion.identity, new Vector3(0.026f, 0.010f, 0.022f), herbMat);
            _plateProp = plateRoot.gameObject;

            // Metal fork extending forward from right hand fingers with impaled golden-brown sausage + steam puffs
            Transform forkRoot = CreateEmpty("EatSausageForkProp", _rightArm.HandRoot, new Vector3(-0.01f, -0.008f, 0.018f), Quaternion.Euler(-14f, -12f, 0f));
            CreateVisualPart("ForkHandle", PrimitiveType.Capsule, forkRoot, new Vector3(0f, 0f, 0.012f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.009f, 0.068f, 0.005f), forkMat);
            CreateVisualPart("ForkBridge", PrimitiveType.Cube, forkRoot, new Vector3(0f, 0f, 0.088f), Quaternion.identity, new Vector3(0.024f, 0.003f, 0.012f), forkMat);
            for (int t = 0; t < 4; t++)
            {
                float tx = -0.009f + t * 0.006f;
                CreateVisualPart("ForkTine" + t, PrimitiveType.Cube, forkRoot, new Vector3(tx, 0f, 0.114f), Quaternion.identity, new Vector3(0.0022f, 0.0022f, 0.042f), forkMat);
            }

            // Impaled sizzling golden-brown sausage across the fork tines
            Renderer sausageRend = CreateVisualPart("ForkSausage", PrimitiveType.Capsule, forkRoot, new Vector3(0f, 0.002f, 0.132f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.025f, 0.048f, 0.025f), sausageMat);
            _sausageVisual = sausageRend != null ? sausageRend.transform : null;
            if (_sausageVisual != null)
            {
                for (int s = -1; s <= 1; s++)
                {
                    CreateVisualPart("SausageSear" + (s + 1), PrimitiveType.Cylinder, _sausageVisual, new Vector3(0f, s * 0.34f, 0f), Quaternion.identity, new Vector3(1.04f, 0.07f, 1.04f), searMat);
                }
            }

            _steamPuffs = new Transform[3];
            for (int i = 0; i < _steamPuffs.Length; i++)
            {
                Renderer puff = CreateVisualPart("SteamPuff" + i, PrimitiveType.Sphere, forkRoot, new Vector3(0f, 0.03f, 0.135f), Quaternion.identity, Vector3.one * 0.015f, steamMat);
                _steamPuffs[i] = puff != null ? puff.transform : null;
            }
            _forkProp = forkRoot.gameObject;

            // --- 2. BRUSH & WASH PROPS: Blue-White Toothbrush + Foam + Shimmering Water Splash Droplets ---
            Material brushBlueMat = CreateMaterial("FPS_ToothbrushBlue", new Color(0.16f, 0.60f, 0.94f, 1f), 0.08f, 0.72f);
            Material brushWhiteMat = CreateMaterial("FPS_ToothbrushWhite", new Color(0.96f, 0.98f, 1.0f, 1f), 0.04f, 0.65f);
            Material bristleMintMat = CreateMaterial("FPS_ToothbrushBristles", new Color(0.68f, 0.96f, 0.94f, 1f), 0.0f, 0.30f);
            Material foamMat = CreateMaterial("FPS_ToothpasteFoam", new Color(0.97f, 0.99f, 1.0f, 1f), 0.0f, 0.45f);
            Material waterMat = CreateTransparentMaterial("FPS_WaterSplash", new Color(0.45f, 0.84f, 1.0f, 0.66f), 0.92f);

            Transform brushRoot = CreateEmpty("ToothbrushProp", _rightArm.HandRoot, new Vector3(-0.01f, -0.005f, 0.012f), Quaternion.Euler(-8f, -14f, 0f));
            CreateVisualPart("BrushHandleBlue", PrimitiveType.Capsule, brushRoot, new Vector3(0f, 0f, 0.022f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.013f, 0.078f, 0.010f), brushBlueMat);
            CreateVisualPart("BrushGripWhite", PrimitiveType.Capsule, brushRoot, new Vector3(0f, 0.002f, 0.010f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.010f, 0.042f, 0.012f), brushWhiteMat);
            CreateVisualPart("BrushNeck", PrimitiveType.Capsule, brushRoot, new Vector3(0f, 0.003f, 0.105f), Quaternion.Euler(84f, 0f, 0f), new Vector3(0.007f, 0.032f, 0.006f), brushWhiteMat);
            CreateVisualPart("BrushHead", PrimitiveType.Capsule, brushRoot, new Vector3(0f, 0.005f, 0.142f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.013f, 0.022f, 0.007f), brushBlueMat);
            CreateVisualPart("BrushBristles", PrimitiveType.Cube, brushRoot, new Vector3(-0.008f, 0.005f, 0.142f), Quaternion.identity, new Vector3(0.012f, 0.011f, 0.028f), bristleMintMat);

            _foamPuffs = new Transform[4];
            for (int i = 0; i < _foamPuffs.Length; i++)
            {
                Vector3 fPos = new Vector3(-0.014f, 0.005f + (i % 2 == 0 ? 0.004f : -0.004f), 0.130f + i * 0.008f);
                Renderer foam = CreateVisualPart("FoamPuff" + i, PrimitiveType.Sphere, brushRoot, fPos, Quaternion.identity, Vector3.one * 0.013f, foamMat);
                _foamPuffs[i] = foam != null ? foam.transform : null;
            }
            _toothbrushProp = brushRoot.gameObject;

            // Shimmering water splash droplets root (positioned in world space near cupped hands during face splash)
            Transform splashRoot = CreateEmpty("WaterSplashDroplets", _armsRoot, Vector3.zero, Quaternion.identity);
            const int dropletCount = 12;
            _waterDroplets = new Transform[dropletCount];
            _waterDropDirs = new Vector3[dropletCount];
            for (int i = 0; i < dropletCount; i++)
            {
                float angle = (i / (float)dropletCount) * Mathf.PI * 2f;
                float spread = 0.55f + (i % 3) * 0.28f;
                _waterDropDirs[i] = new Vector3(Mathf.Cos(angle) * spread, 0.55f + Mathf.Abs(Mathf.Sin(angle)) * 0.65f, -0.25f + (i % 2) * 0.25f).normalized;
                Renderer drop = CreateVisualPart("WaterDrop" + i, PrimitiveType.Sphere, splashRoot, Vector3.zero, Quaternion.identity, Vector3.one * 0.012f, waterMat);
                _waterDroplets[i] = drop != null ? drop.transform : null;
            }
            _waterSplashRoot = splashRoot.gameObject;

            // --- 3. EAT PHO PROPS: White Ceramic Hanoi Phở Bowl (left hand) + Wooden Chopsticks & Noodle/Beef Bite (right hand) ---
            Material phoBowlWhiteMat = CreateMaterial("FPS_PhoBowlCeramic", new Color(0.97f, 0.97f, 0.95f, 1f), 0.02f, 0.82f);
            Material phoBowlBlueTrimMat = CreateMaterial("FPS_PhoBowlBlueTrim", new Color(0.14f, 0.34f, 0.62f, 1f), 0.04f, 0.78f);
            Material phoBrothMat = CreateMaterial("FPS_PhoBrothGold", new Color(0.84f, 0.60f, 0.22f, 1f), 0.05f, 0.88f);
            Material phoNoodleMat = CreateMaterial("FPS_PhoNoodleWhite", new Color(0.96f, 0.94f, 0.86f, 1f), 0.0f, 0.38f);
            Material phoBeefMat = CreateMaterial("FPS_PhoRareBeef", new Color(0.56f, 0.27f, 0.19f, 1f), 0.02f, 0.48f);
            Material phoScallionMat = CreateMaterial("FPS_PhoScallionGreen", new Color(0.22f, 0.66f, 0.24f, 1f), 0.0f, 0.36f);
            Material phoChiliMat = CreateMaterial("FPS_PhoChiliRed", new Color(0.86f, 0.18f, 0.12f, 1f), 0.02f, 0.55f);
            Material chopstickWoodMat = CreateMaterial("FPS_ChopstickWood", new Color(0.68f, 0.48f, 0.26f, 1f), 0.02f, 0.42f);

            // White ceramic bowl resting on palm underside (local +Y points UP once left hand flips palm-up)
            Transform phoBowlRoot = CreateEmpty("EatPhoBowlProp", _leftArm.HandRoot, new Vector3(-0.02f, -0.042f, 0.048f), Quaternion.Euler(180f, 0f, 0f));
            CreateVisualPart("PhoBowlFoot", PrimitiveType.Cylinder, phoBowlRoot, new Vector3(0f, 0.006f, 0f), Quaternion.identity, new Vector3(0.095f, 0.008f, 0.095f), phoBowlWhiteMat);
            CreateVisualPart("PhoBowlLower", PrimitiveType.Cylinder, phoBowlRoot, new Vector3(0f, 0.024f, 0f), Quaternion.identity, new Vector3(0.142f, 0.020f, 0.142f), phoBowlWhiteMat);
            CreateVisualPart("PhoBowlUpper", PrimitiveType.Cylinder, phoBowlRoot, new Vector3(0f, 0.052f, 0f), Quaternion.identity, new Vector3(0.184f, 0.024f, 0.184f), phoBowlWhiteMat);
            // Delicate Bát Tràng blue outer band strictly BELOW the broth top surface so golden broth stays 100% visible!
            CreateVisualPart("PhoBowlBlueStripe", PrimitiveType.Cylinder, phoBowlRoot, new Vector3(0f, 0.062f, 0f), Quaternion.identity, new Vector3(0.188f, 0.0045f, 0.188f), phoBowlBlueTrimMat);

            // Warm golden Hanoi beef broth surface sitting cleanly on top inside the white ceramic rim
            CreateVisualPart("PhoBrothSurface", PrimitiveType.Cylinder, phoBowlRoot, new Vector3(0f, 0.075f, 0f), Quaternion.identity, new Vector3(0.172f, 0.003f, 0.172f), phoBrothMat);

            // White flat rice noodles (bánh phở) layered cleanly on top of the golden broth
            CreateVisualPart("PhoNoodleStripA", PrimitiveType.Cube, phoBowlRoot, new Vector3(-0.022f, 0.0785f, 0.012f), Quaternion.Euler(0f, 22f, 0f), new Vector3(0.088f, 0.0035f, 0.014f), phoNoodleMat);
            CreateVisualPart("PhoNoodleStripB", PrimitiveType.Cube, phoBowlRoot, new Vector3(0.018f, 0.0788f, -0.018f), Quaternion.Euler(0f, -34f, 0f), new Vector3(0.092f, 0.0035f, 0.013f), phoNoodleMat);
            CreateVisualPart("PhoNoodleStripC", PrimitiveType.Cube, phoBowlRoot, new Vector3(-0.005f, 0.0792f, -0.028f), Quaternion.Euler(0f, 68f, 0f), new Vector3(0.076f, 0.0035f, 0.012f), phoNoodleMat);
            CreateVisualPart("PhoNoodleStripD", PrimitiveType.Cube, phoBowlRoot, new Vector3(0.026f, 0.0786f, 0.024f), Quaternion.Euler(0f, -72f, 0f), new Vector3(0.072f, 0.0035f, 0.012f), phoNoodleMat);

            // Tender sliced rare beef (thịt bò tái chín)
            CreateVisualPart("PhoBeefSliceA", PrimitiveType.Sphere, phoBowlRoot, new Vector3(-0.028f, 0.081f, -0.014f), Quaternion.Euler(0f, 18f, 0f), new Vector3(0.052f, 0.008f, 0.032f), phoBeefMat);
            CreateVisualPart("PhoBeefSliceB", PrimitiveType.Sphere, phoBowlRoot, new Vector3(0.024f, 0.0815f, 0.010f), Quaternion.Euler(0f, -26f, 0f), new Vector3(0.048f, 0.008f, 0.030f), phoBeefMat);
            CreateVisualPart("PhoBeefSliceC", PrimitiveType.Sphere, phoBowlRoot, new Vector3(0.004f, 0.0812f, 0.034f), Quaternion.Euler(0f, 44f, 0f), new Vector3(0.044f, 0.0075f, 0.028f), phoBeefMat);

            // Green scallion rings (hành lá) & chili dot floating on broth
            Vector3[] scallionOffsets =
            {
                new Vector3(-0.038f, 0.0808f, 0.024f),
                new Vector3(0.014f, 0.0808f, -0.036f),
                new Vector3(0.042f, 0.0808f, -0.006f),
                new Vector3(-0.010f, 0.0808f, 0.005f),
                new Vector3(-0.044f, 0.0808f, -0.022f),
                new Vector3(0.030f, 0.0808f, 0.032f)
            };
            for (int i = 0; i < scallionOffsets.Length; i++)
            {
                CreateVisualPart("PhoScallion" + i, PrimitiveType.Cylinder, phoBowlRoot, scallionOffsets[i], Quaternion.identity, new Vector3(0.014f, 0.0025f, 0.014f), phoScallionMat);
            }
            CreateVisualPart("PhoChiliDot", PrimitiveType.Cylinder, phoBowlRoot, new Vector3(0.008f, 0.0812f, -0.008f), Quaternion.identity, new Vector3(0.010f, 0.0028f, 0.010f), phoChiliMat);

            // Rising wisps of hot Phở steam
            _phoSteamPuffs = new Transform[4];
            for (int i = 0; i < _phoSteamPuffs.Length; i++)
            {
                Renderer puff = CreateVisualPart("PhoSteamPuff" + i, PrimitiveType.Sphere, phoBowlRoot, new Vector3(0f, 0.09f, 0f), Quaternion.identity, Vector3.one * 0.018f, steamMat);
                _phoSteamPuffs[i] = puff != null ? puff.transform : null;
            }
            _phoBowlProp = phoBowlRoot.gameObject;

            // Pair of wooden chopsticks held in right hand + lifted Phở noodles & rare beef slice
            Transform chopsticksRoot = CreateEmpty("EatPhoChopsticksProp", _rightArm.HandRoot, new Vector3(-0.014f, -0.008f, 0.016f), Quaternion.Euler(-10f, -15f, 0f));
            Mesh chopstickMesh = RegisterMesh(CreateTaperedCapsuleMesh(0.0036f, 0.0018f, 0.215f, 8, 2, 1f));

            // Lower stationary chopstick
            CreateCustomMeshPart("PhoLowerChopstick", chopsticksRoot, new Vector3(-0.002f, -0.006f, -0.038f), Quaternion.Euler(2.5f, 1.2f, 0f), Vector3.one, chopstickMesh, chopstickWoodMat);

            // Upper pivoting chopstick (opens/closes on dip-and-lift)
            _phoUpperChopstickBaseRot = Quaternion.Euler(-1.5f, -1.2f, 0f);
            _phoUpperChopstick = CreateEmpty("PhoUpperChopstickPivot", chopsticksRoot, new Vector3(0.003f, 0.006f, -0.038f), _phoUpperChopstickBaseRot);
            CreateCustomMeshPart("PhoUpperChopstickMesh", _phoUpperChopstick, Vector3.zero, Quaternion.identity, Vector3.one, chopstickMesh, chopstickWoodMat);

            // Lifted Phở noodle strands + tender beef slice + scallion at chopstick tips
            Transform biteRoot = CreateEmpty("PhoLiftedBite", chopsticksRoot, new Vector3(0f, 0.001f, 0.168f), Quaternion.identity);
            CreateVisualPart("BiteBeefSlice", PrimitiveType.Sphere, biteRoot, new Vector3(0f, 0.002f, 0f), Quaternion.Euler(14f, 20f, 0f), new Vector3(0.026f, 0.012f, 0.032f), phoBeefMat);
            CreateVisualPart("BiteNoodleStrandA", PrimitiveType.Capsule, biteRoot, new Vector3(-0.008f, -0.024f, 0.002f), Quaternion.Euler(6f, 0f, 8f), new Vector3(0.007f, 0.028f, 0.004f), phoNoodleMat);
            CreateVisualPart("BiteNoodleStrandB", PrimitiveType.Capsule, biteRoot, new Vector3(0.002f, -0.028f, -0.003f), Quaternion.Euler(-5f, 0f, -4f), new Vector3(0.007f, 0.032f, 0.004f), phoNoodleMat);
            CreateVisualPart("BiteNoodleStrandC", PrimitiveType.Capsule, biteRoot, new Vector3(0.010f, -0.022f, 0.004f), Quaternion.Euler(4f, 0f, -10f), new Vector3(0.0065f, 0.025f, 0.004f), phoNoodleMat);
            CreateVisualPart("BiteScallionBit", PrimitiveType.Sphere, biteRoot, new Vector3(0.004f, 0.008f, 0.006f), Quaternion.identity, new Vector3(0.009f, 0.006f, 0.009f), phoScallionMat);
            _phoBiteVisual = biteRoot.gameObject;
            _phoBiteVisual.SetActive(false);

            _phoChopsticksProp = chopsticksRoot.gameObject;

            // --- 4. HONDA / HANOI HALF-FACE HELMET PROP (PutOnHelmet / TakeOffHelmet) ---
            BuildHalfFaceHelmetProp();

            // --- 5. PHÚ ĐÔ GYM WORKOUT PROPS (Olympic Barbell, Hex Dumbbells, Pull-Up Bar) ---
            BuildGymWorkoutProps();
        }

        private void BuildGymWorkoutProps()
        {
            // Shared URP Lit materials reused across all 1P Gym workout props (zero colliders, ShadowCastingMode.Off)
            Material chromeMat = CreateMaterial("FPS_GymChromeSteel", new Color(0.84f, 0.87f, 0.90f, 1f), 0.92f, 0.88f);
            Material knurlMat = CreateMaterial("FPS_GymKnurlSteel", new Color(0.24f, 0.26f, 0.30f, 1f), 0.72f, 0.42f);
            Material darkSteelMat = CreateMaterial("FPS_GymDarkSteel", new Color(0.14f, 0.16f, 0.19f, 1f), 0.65f, 0.52f);
            Material plateRedMat = CreateMaterial("FPS_GymBumperRed", new Color(0.80f, 0.16f, 0.18f, 1f), 0.04f, 0.38f);
            Material plateCharcoalMat = CreateMaterial("FPS_GymBumperCharcoal", new Color(0.15f, 0.16f, 0.18f, 1f), 0.05f, 0.34f);
            Material gripTapeMat = CreateMaterial("FPS_GymGripEmerald", new Color(0.14f, 0.68f, 0.44f, 1f), 0.04f, 0.30f);

            // 5A. OLYMPIC BARBELL (1.45m chrome bar + knurled grips + collars + twin red/charcoal bumper plates per side)
            Transform barbellRoot = CreateEmpty("GymOlympicBarbellProp", _armsRoot, Vector3.zero, Quaternion.identity);
            // Main chrome shaft (length 1.45m along X: Cylinder default height=2, so yScale=0.725 -> 1.45m!)
            CreateVisualPart("BarbellShaft", PrimitiveType.Cylinder, barbellRoot, Vector3.zero, Quaternion.Euler(0f, 0f, 90f),
                new Vector3(0.029f, 0.725f, 0.029f), chromeMat);
            // Center & wide knurled grip bands
            CreateVisualPart("BarbellCenterKnurl", PrimitiveType.Cylinder, barbellRoot, Vector3.zero, Quaternion.Euler(0f, 0f, 90f),
                new Vector3(0.0315f, 0.055f, 0.0315f), knurlMat);
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "L" : "R";
                // Knurled hand grip zone
                CreateVisualPart("BarbellKnurl_" + tag, PrimitiveType.Cylinder, barbellRoot,
                    new Vector3(side * 0.29f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f),
                    new Vector3(0.0315f, 0.095f, 0.0315f), knurlMat);
                // Chrome grip ring marker
                CreateVisualPart("BarbellRing_" + tag, PrimitiveType.Cylinder, barbellRoot,
                    new Vector3(side * 0.29f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f),
                    new Vector3(0.0325f, 0.008f, 0.0325f), chromeMat);
                // Rotating Olympic sleeve + inner stop flange + outer lock collar
                CreateVisualPart("BarbellSleeve_" + tag, PrimitiveType.Cylinder, barbellRoot,
                    new Vector3(side * 0.585f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f),
                    new Vector3(0.048f, 0.145f, 0.048f), chromeMat);
                CreateVisualPart("BarbellFlange_" + tag, PrimitiveType.Cylinder, barbellRoot,
                    new Vector3(side * 0.445f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f),
                    new Vector3(0.072f, 0.012f, 0.072f), chromeMat);
                CreateVisualPart("BarbellCollar_" + tag, PrimitiveType.Cylinder, barbellRoot,
                    new Vector3(side * 0.625f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f),
                    new Vector3(0.068f, 0.018f, 0.068f), darkSteelMat);

                // Inner 25kg Red Rubber Bumper Plate + chrome center hub
                CreateVisualPart("PlateRed_" + tag, PrimitiveType.Cylinder, barbellRoot,
                    new Vector3(side * 0.495f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f),
                    new Vector3(0.310f, 0.020f, 0.310f), plateRedMat);
                CreateVisualPart("PlateRedHub_" + tag, PrimitiveType.Cylinder, barbellRoot,
                    new Vector3(side * 0.495f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f),
                    new Vector3(0.088f, 0.022f, 0.088f), chromeMat);

                // Outer 15kg Charcoal Rubber Bumper Plate + chrome center hub
                CreateVisualPart("PlateCharcoal_" + tag, PrimitiveType.Cylinder, barbellRoot,
                    new Vector3(side * 0.558f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f),
                    new Vector3(0.264f, 0.017f, 0.264f), plateCharcoalMat);
                CreateVisualPart("PlateCharcoalHub_" + tag, PrimitiveType.Cylinder, barbellRoot,
                    new Vector3(side * 0.558f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f),
                    new Vector3(0.082f, 0.019f, 0.082f), chromeMat);
            }

            _barbellLeftGripAnchor = CreateEmpty("BarbellLeftGripAnchor", barbellRoot, new Vector3(-0.29f, 0f, 0f), Quaternion.identity);
            _barbellRightGripAnchor = CreateEmpty("BarbellRightGripAnchor", barbellRoot, new Vector3(0.29f, 0f, 0f), Quaternion.identity);
            _barbellProp = barbellRoot.gameObject;
            _barbellProp.SetActive(false);

            // 5B. PAIR OF BLACK HEX DUMBBELLS WITH CHROME HANDLES (held directly inside left & right palms)
            Mesh hexHeadMesh = RegisterMesh(CreateHexPrismXMesh(radius: 0.056f, length: 0.052f));
            _leftDumbbellProp = BuildSingleHexDumbbell("GymLeftHexDumbbellProp", _leftArm.HandRoot, hexHeadMesh, chromeMat, knurlMat, plateCharcoalMat);
            _rightDumbbellProp = BuildSingleHexDumbbell("GymRightHexDumbbellProp", _rightArm.HandRoot, hexHeadMesh, chromeMat, knurlMat, plateCharcoalMat);

            // 5C. OVERHEAD KNURLED DARK-STEEL PULL-UP BAR
            Transform pullUpRoot = CreateEmpty("GymPullUpBarProp", _armsRoot, Vector3.zero, Quaternion.identity);
            CreateVisualPart("PullUpCrossbar", PrimitiveType.Cylinder, pullUpRoot, Vector3.zero, Quaternion.Euler(0f, 0f, 90f),
                new Vector3(0.032f, 0.65f, 0.032f), darkSteelMat);
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "L" : "R";
                // Knurled grip sleeves + emerald gym accent rings where hands grip
                CreateVisualPart("PullUpGrip_" + tag, PrimitiveType.Cylinder, pullUpRoot,
                    new Vector3(side * 0.28f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f),
                    new Vector3(0.036f, 0.085f, 0.036f), knurlMat);
                CreateVisualPart("PullUpGripBand_" + tag, PrimitiveType.Cylinder, pullUpRoot,
                    new Vector3(side * 0.19f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f),
                    new Vector3(0.037f, 0.010f, 0.037f), gripTapeMat);
                // Power-rack side mounting arms extending cleanly upward/outward
                CreateVisualPart("PullUpMountArm_" + tag, PrimitiveType.Cube, pullUpRoot,
                    new Vector3(side * 0.58f, 0.06f, 0.04f), Quaternion.Euler(18f, 0f, 0f),
                    new Vector3(0.042f, 0.18f, 0.042f), darkSteelMat);
            }

            _pullUpLeftGripAnchor = CreateEmpty("PullUpLeftGripAnchor", pullUpRoot, new Vector3(-0.28f, 0f, 0f), Quaternion.identity);
            _pullUpRightGripAnchor = CreateEmpty("PullUpRightGripAnchor", pullUpRoot, new Vector3(0.28f, 0f, 0f), Quaternion.identity);
            _pullUpBarProp = pullUpRoot.gameObject;
            _pullUpBarProp.SetActive(false);
        }

        private static GameObject BuildSingleHexDumbbell(
            string name,
            Transform handRoot,
            Mesh hexHeadMesh,
            Material chromeMat,
            Material knurlMat,
            Material rubberMat)
        {
            // Seated squarely along local X inside the curled palm & fingers
            Transform root = CreateEmpty(name, handRoot, new Vector3(0f, -0.012f, 0.008f), Quaternion.identity);
            CreateVisualPart("DumbbellHandle", PrimitiveType.Cylinder, root, Vector3.zero, Quaternion.Euler(0f, 0f, 90f),
                new Vector3(0.027f, 0.072f, 0.027f), chromeMat);
            CreateVisualPart("DumbbellKnurl", PrimitiveType.Cylinder, root, Vector3.zero, Quaternion.Euler(0f, 0f, 90f),
                new Vector3(0.029f, 0.042f, 0.029f), knurlMat);

            CreateCustomMeshPart("HexHeadL", root, new Vector3(-0.088f, 0f, 0f), Quaternion.identity, Vector3.one, hexHeadMesh, rubberMat);
            CreateCustomMeshPart("HexHeadR", root, new Vector3(0.088f, 0f, 0f), Quaternion.identity, Vector3.one, hexHeadMesh, rubberMat);
            CreateVisualPart("EndCapL", PrimitiveType.Cylinder, root, new Vector3(-0.115f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f),
                new Vector3(0.046f, 0.004f, 0.046f), chromeMat);
            CreateVisualPart("EndCapR", PrimitiveType.Cylinder, root, new Vector3(0.115f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f),
                new Vector3(0.046f, 0.004f, 0.046f), chromeMat);

            root.gameObject.SetActive(false);
            return root.gameObject;
        }

        /// <summary>
        /// Generates a crisp flat-shaded 6-sided hexagonal prism mesh aligned along the local X axis
        /// for authentic commercial gym rubber hex dumbbells (outward-verified winding).
        /// </summary>
        private static Mesh CreateHexPrismXMesh(float radius, float length)
        {
            const int sides = 6;
            float halfLen = length * 0.5f;
            List<Vector3> verts = new List<Vector3>(sides * 4 + (sides + 1) * 2);
            List<Vector2> uvs = new List<Vector2>(verts.Capacity);
            List<int> tris = new List<int>(sides * 12);

            // 6 flat-shaded bevelled/crisp side faces
            for (int i = 0; i < sides; i++)
            {
                float t0 = (i / (float)sides) * Mathf.PI * 2f;
                float t1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 a = new Vector3(-halfLen, Mathf.Cos(t0) * radius, Mathf.Sin(t0) * radius);
                Vector3 b = new Vector3(halfLen, Mathf.Cos(t0) * radius, Mathf.Sin(t0) * radius);
                Vector3 c = new Vector3(-halfLen, Mathf.Cos(t1) * radius, Mathf.Sin(t1) * radius);
                Vector3 d = new Vector3(halfLen, Mathf.Cos(t1) * radius, Mathf.Sin(t1) * radius);

                int baseIdx = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(0f, 1f)); uvs.Add(new Vector2(1f, 1f));

                // Outward winding: Cross(C-A, B-A) points radially outward
                tris.Add(baseIdx + 0); tris.Add(baseIdx + 2); tris.Add(baseIdx + 1);
                tris.Add(baseIdx + 1); tris.Add(baseIdx + 2); tris.Add(baseIdx + 3);
            }

            // Left cap (-X outward) & Right cap (+X outward)
            for (int cap = 0; cap < 2; cap++)
            {
                bool isRight = cap == 1;
                float x = isRight ? halfLen : -halfLen;
                int centerIdx = verts.Count;
                verts.Add(new Vector3(x, 0f, 0f));
                uvs.Add(new Vector2(0.5f, 0.5f));

                for (int i = 0; i < sides; i++)
                {
                    float t = (i / (float)sides) * Mathf.PI * 2f;
                    verts.Add(new Vector3(x, Mathf.Cos(t) * radius, Mathf.Sin(t) * radius));
                    uvs.Add(new Vector2(0.5f + 0.5f * Mathf.Cos(t), 0.5f + 0.5f * Mathf.Sin(t)));
                }

                for (int i = 0; i < sides; i++)
                {
                    int p0 = centerIdx + 1 + i;
                    int p1 = centerIdx + 1 + ((i + 1) % sides);
                    if (isRight)
                    {
                        tris.Add(centerIdx); tris.Add(p0); tris.Add(p1);
                    }
                    else
                    {
                        tris.Add(centerIdx); tris.Add(p1); tris.Add(p0);
                    }
                }
            }

            Mesh mesh = new Mesh { name = "FPS_GymHexDumbbellHead" };
            mesh.vertices = verts.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void BuildHalfFaceHelmetProp()
        {
            Material shellMat = CreateMaterial("FPS_HelmetShellNavy", new Color(0.11f, 0.15f, 0.23f, 1f), 0.16f, 0.78f);
            Material linerMat = CreateMaterial("FPS_HelmetInnerLiner", new Color(0.09f, 0.095f, 0.11f, 1f), 0.0f, 0.16f);
            Material stripeMat = CreateMaterial("FPS_HelmetWhiteStripe", new Color(0.96f, 0.97f, 0.99f, 1f), 0.08f, 0.80f);
            Material accentRedMat = CreateMaterial("FPS_HelmetHondaRed", new Color(0.84f, 0.14f, 0.15f, 1f), 0.12f, 0.70f);
            Material trimRubberMat = CreateMaterial("FPS_HelmetRimBlack", new Color(0.06f, 0.065f, 0.075f, 1f), 0.05f, 0.30f);
            Material hingeSilverMat = CreateMaterial("FPS_HelmetHingeMetal", new Color(0.76f, 0.79f, 0.84f, 1f), 0.85f, 0.82f);
            Material visorMat = CreateTransparentMaterial("FPS_HelmetClearVisor", new Color(0.74f, 0.88f, 0.98f, 0.36f), 0.95f);

            Transform helmetRoot = CreateEmpty("HalfFaceHelmetProp", _armsRoot, Vector3.zero, Quaternion.identity);
            Transform shellGroup = CreateEmpty("HelmetShellGroup", helmetRoot, Vector3.zero, Quaternion.identity);

            // Hollow sculpted half-face outer shell + dark interior padded liner
            Mesh outerShellMesh = RegisterMesh(CreateHalfFaceHelmetShellMesh(0.118f, 20, 9, inwardNormals: false));
            Mesh innerLinerMesh = RegisterMesh(CreateHalfFaceHelmetShellMesh(0.106f, 18, 8, inwardNormals: true));
            Mesh centerStripeMesh = RegisterMesh(CreateHelmetCenterStripeMesh(0.1202f, 0.015f, 16));

            CreateCustomMeshPart("HelmetOuterShell", shellGroup, Vector3.zero, Quaternion.identity, Vector3.one, outerShellMesh, shellMat);
            CreateCustomMeshPart("HelmetInnerLiner", shellGroup, Vector3.zero, Quaternion.identity, Vector3.one, innerLinerMesh, linerMat);
            CreateCustomMeshPart("HelmetWhiteStripe", shellGroup, Vector3.zero, Quaternion.identity, Vector3.one, centerStripeMesh, stripeMat);

            // Subtle Honda red side accent dots + matte rubber brow edge + visor temple hinges
            CreateVisualPart("HelmetSideEmblemLeft", PrimitiveType.Cube, shellGroup, new Vector3(-0.115f, 0.030f, -0.015f), Quaternion.Euler(0f, 0f, 12f), new Vector3(0.008f, 0.016f, 0.048f), accentRedMat);
            CreateVisualPart("HelmetSideEmblemRight", PrimitiveType.Cube, shellGroup, new Vector3(0.115f, 0.030f, -0.015f), Quaternion.Euler(0f, 0f, -12f), new Vector3(0.008f, 0.016f, 0.048f), accentRedMat);
            CreateVisualPart("HelmetHingeLeft", PrimitiveType.Cylinder, shellGroup, new Vector3(-0.118f, 0.016f, 0.014f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.026f, 0.007f, 0.026f), hingeSilverMat);
            CreateVisualPart("HelmetHingeRight", PrimitiveType.Cylinder, shellGroup, new Vector3(0.118f, 0.016f, 0.014f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.026f, 0.007f, 0.026f), hingeSilverMat);

            // Chin strap & quick-release red buckle hanging below the ear rims
            CreateVisualPart("ChinStrapLeft", PrimitiveType.Cube, shellGroup, new Vector3(-0.098f, -0.072f, 0.008f), Quaternion.Euler(0f, 0f, 16f), new Vector3(0.008f, 0.088f, 0.018f), trimRubberMat);
            CreateVisualPart("ChinStrapRight", PrimitiveType.Cube, shellGroup, new Vector3(0.098f, -0.072f, 0.008f), Quaternion.Euler(0f, 0f, -16f), new Vector3(0.008f, 0.088f, 0.018f), trimRubberMat);
            CreateVisualPart("ChinStrapBuckle", PrimitiveType.Cube, shellGroup, new Vector3(-0.084f, -0.114f, 0.010f), Quaternion.identity, new Vector3(0.016f, 0.022f, 0.022f), accentRedMat);

            // Hinged translucent curved clear visor (pivots cleanly at the temple axis!)
            _helmetVisorPivot = CreateEmpty("HelmetVisorPivot", helmetRoot, new Vector3(0f, 0.016f, 0.014f), Quaternion.identity);
            Mesh visorMesh = RegisterMesh(CreateCurvedVisorMesh(0.125f, 68f, 0.096f, 16));
            CreateCustomMeshPart("HelmetVisorShield", _helmetVisorPivot, Vector3.zero, Quaternion.identity, Vector3.one, visorMesh, visorMat);
            CreateVisualPart("VisorTopTrim", PrimitiveType.Cube, _helmetVisorPivot, new Vector3(0f, 0.024f, 0.122f), Quaternion.identity, new Vector3(0.135f, 0.008f, 0.008f), trimRubberMat);
            CreateVisualPart("VisorFingerTabRight", PrimitiveType.Cube, _helmetVisorPivot, new Vector3(0.095f, -0.068f, 0.082f), Quaternion.Euler(0f, 42f, 0f), new Vector3(0.028f, 0.012f, 0.014f), trimRubberMat);

            // Exact left & right hand grip anchors on the helmet cheek rims
            _helmetLeftGripAnchor = CreateEmpty("HelmetLeftGripAnchor", helmetRoot, new Vector3(-0.124f, -0.018f, 0.010f), Quaternion.identity);
            _helmetRightGripAnchor = CreateEmpty("HelmetRightGripAnchor", helmetRoot, new Vector3(0.124f, -0.018f, 0.010f), Quaternion.identity);

            _helmetShellGroup = shellGroup.gameObject;
            _helmetProp = helmetRoot.gameObject;
            _helmetProp.SetActive(false);
        }

        /// <summary>
        /// Generates a smooth low-poly hollow half-face helmet shell mesh (+Z = front face opening,
        /// +Y = crown, dipping cleanly around ears and rear neck).
        /// </summary>
        private static Mesh CreateHalfFaceHelmetShellMesh(float radius, int yawSegs, int pitchRings, bool inwardNormals)
        {
            Mesh mesh = new Mesh { name = inwardNormals ? "FPS_HelmetInnerLiner" : "FPS_HelmetOuterShell" };
            int yCount = Mathf.Max(10, yawSegs);
            int pCount = Mathf.Max(5, pitchRings);
            int ringVerts = yCount + 1;

            Vector3[] verts = new Vector3[(pCount + 1) * ringVerts];
            Vector2[] uvs = new Vector2[verts.Length];

            for (int r = 0; r <= pCount; r++)
            {
                float v = r / (float)pCount; // 0 = top crown (+90 deg), 1 = sculpted bottom skirt
                for (int s = 0; s <= yCount; s++)
                {
                    float u = s / (float)yCount;
                    float azim = u * Mathf.PI * 2f; // 0 = +Z front, PI/2 = +X right, PI = -Z back
                    float cosA = Mathf.Cos(azim);
                    float sinA = Mathf.Sin(azim);

                    // Higher brow cutout at front (+Z, cosA > 0), deeper ear & rear neck coverage on sides/back
                    float frontCutout = Mathf.Clamp01((cosA - 0.15f) / 0.85f);
                    float bottomElevDeg = Mathf.Lerp(-24f, 12f, frontCutout * frontCutout);
                    float elevRad = Mathf.Lerp(89.5f, bottomElevDeg, v) * Mathf.Deg2Rad;

                    float cosE = Mathf.Cos(elevRad);
                    float sinE = Mathf.Sin(elevRad);
                    float x = sinA * cosE * radius * 0.96f;
                    float y = sinE * radius * 1.03f;
                    float z = cosA * cosE * radius * 1.08f;

                    int idx = r * ringVerts + s;
                    verts[idx] = new Vector3(x, y, z);
                    uvs[idx] = new Vector2(u, v);
                }
            }

            int[] tris = new int[pCount * yCount * 6];
            int ti = 0;
            for (int r = 0; r < pCount; r++)
            {
                int rowA = r * ringVerts;
                int rowB = (r + 1) * ringVerts;
                for (int s = 0; s < yCount; s++)
                {
                    int a = rowA + s;
                    int b = rowA + s + 1;
                    int c = rowB + s;
                    int d = rowB + s + 1;

                    if (inwardNormals)
                    {
                        tris[ti++] = a;
                        tris[ti++] = b;
                        tris[ti++] = c;
                        tris[ti++] = b;
                        tris[ti++] = d;
                        tris[ti++] = c;
                    }
                    else
                    {
                        tris[ti++] = a;
                        tris[ti++] = c;
                        tris[ti++] = b;
                        tris[ti++] = b;
                        tris[ti++] = c;
                        tris[ti++] = d;
                    }
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Generates a smooth white racing stripe ribbon hugging the helmet shell from front brow over the crown to rear neck.
        /// </summary>
        private static Mesh CreateHelmetCenterStripeMesh(float radius, float halfWidth, int segs)
        {
            Mesh mesh = new Mesh { name = "FPS_HelmetCenterStripe" };
            int count = Mathf.Max(8, segs);
            Vector3[] verts = new Vector3[(count + 1) * 2];
            Vector2[] uvs = new Vector2[verts.Length];

            // Angle from front brow (+14 deg) over top (+90 deg) to rear neck (+202 deg)
            for (int i = 0; i <= count; i++)
            {
                float t = i / (float)count;
                float ang = Mathf.Lerp(14f, 202f, t) * Mathf.Deg2Rad;
                float y = Mathf.Sin(ang) * radius * 1.03f;
                float z = Mathf.Cos(ang) * radius * 1.08f;

                verts[i * 2] = new Vector3(-halfWidth, y, z);
                verts[i * 2 + 1] = new Vector3(halfWidth, y, z);
                uvs[i * 2] = new Vector2(0f, t);
                uvs[i * 2 + 1] = new Vector2(1f, t);
            }

            int[] tris = new int[count * 6];
            int ti = 0;
            for (int i = 0; i < count; i++)
            {
                int a = i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                tris[ti++] = a;
                tris[ti++] = b;
                tris[ti++] = c;
                tris[ti++] = b;
                tris[ti++] = d;
                tris[ti++] = c;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Generates a smooth curved half-face clear visor shield centered around the temple hinge pivot (+Z forward).
        /// </summary>
        private static Mesh CreateCurvedVisorMesh(float radius, float halfAngleDeg, float height, int segs)
        {
            Mesh mesh = new Mesh { name = "FPS_HelmetCurvedVisor" };
            int count = Mathf.Max(8, segs);
            // Double-sided so the clear visor catches subtle sheen cleanly from inside (1st-person) and outside!
            int halfVerts = (count + 1) * 2;
            Vector3[] verts = new Vector3[halfVerts * 2];
            Vector2[] uvs = new Vector2[verts.Length];

            float topY = 0.024f;
            float botY = topY - height;

            for (int i = 0; i <= count; i++)
            {
                float t = i / (float)count;
                float ang = Mathf.Lerp(-halfAngleDeg, halfAngleDeg, t) * Mathf.Deg2Rad;
                float x = Mathf.Sin(ang) * radius;
                float z = Mathf.Cos(ang) * radius;
                // Gentle tapered bottom curve at the cheek edges
                float edgeLift = Mathf.Pow(Mathf.Abs(t * 2f - 1f), 2f) * 0.026f;

                Vector3 topPt = new Vector3(x, topY, z);
                Vector3 botPt = new Vector3(x, botY + edgeLift, z * 1.03f);

                verts[i * 2] = topPt;
                verts[i * 2 + 1] = botPt;
                uvs[i * 2] = new Vector2(t, 1f);
                uvs[i * 2 + 1] = new Vector2(t, 0f);

                verts[halfVerts + i * 2] = topPt;
                verts[halfVerts + i * 2 + 1] = botPt;
                uvs[halfVerts + i * 2] = new Vector2(t, 1f);
                uvs[halfVerts + i * 2 + 1] = new Vector2(t, 0f);
            }

            int[] tris = new int[count * 12];
            int ti = 0;
            for (int i = 0; i < count; i++)
            {
                // Front/outer face (outward normal along +Z for crisp URP Lit sheen)
                int a = i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                tris[ti++] = a;
                tris[ti++] = b;
                tris[ti++] = c;
                tris[ti++] = b;
                tris[ti++] = d;
                tris[ti++] = c;

                // Inner face (inward normal facing 1st-person rider when tapping visor down)
                int ia = halfVerts + a;
                int ib = halfVerts + b;
                int ic = halfVerts + c;
                int id = halfVerts + d;
                tris[ti++] = ia;
                tris[ti++] = ic;
                tris[ti++] = ib;
                tris[ti++] = ib;
                tris[ti++] = ic;
                tris[ti++] = id;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private Mesh RegisterMesh(Mesh mesh)
        {
            if (mesh != null)
            {
                _generatedMeshes.Add(mesh);
            }
            return mesh;
        }

        /// <summary>
        /// Generates a smooth tapered capsule-like loft along +Z (from z=0 to z=length) with hemispherical end caps
        /// and optional vertical ovalization (<paramref name="flattenY"/>). Eliminates sharp box edges on arms, wrists,
        /// sculpted palms, and articulated finger phalanges.
        /// </summary>
        private static Mesh CreateTaperedCapsuleMesh(float rStart, float rEnd, float length, int radialSegs, int bodyRings, float flattenY)
        {
            Mesh mesh = new Mesh { name = "FPS_TaperedLoft" };
            int rCount = Mathf.Max(6, radialSegs);
            int rings = Mathf.Max(1, bodyRings);
            const int capRings = 2;

            // Profile ring list: start cap (2 rings + pole) + body (rings + 1) + end cap (2 rings + pole)
            List<Vector2> profile = new List<Vector2>(); // (z, radius)
            profile.Add(new Vector2(-rStart * 0.65f, 0.0002f));
            for (int c = capRings - 1; c >= 1; c--)
            {
                float a = (c / (float)capRings) * (Mathf.PI * 0.5f);
                profile.Add(new Vector2(-Mathf.Sin(a) * rStart * 0.65f, Mathf.Cos(a) * rStart));
            }

            for (int b = 0; b <= rings; b++)
            {
                float t = b / (float)rings;
                profile.Add(new Vector2(t * length, Mathf.Lerp(rStart, rEnd, t)));
            }

            for (int c = 1; c < capRings; c++)
            {
                float a = (c / (float)capRings) * (Mathf.PI * 0.5f);
                profile.Add(new Vector2(length + Mathf.Sin(a) * rEnd * 0.65f, Mathf.Cos(a) * rEnd));
            }
            profile.Add(new Vector2(length + rEnd * 0.65f, 0.0002f));

            int ringVerts = rCount + 1;
            int totalRings = profile.Count;
            Vector3[] verts = new Vector3[totalRings * ringVerts];
            Vector2[] uvs = new Vector2[verts.Length];

            for (int p = 0; p < totalRings; p++)
            {
                float z = profile[p].x;
                float r = profile[p].y;
                float v = p / (float)(totalRings - 1);
                for (int s = 0; s <= rCount; s++)
                {
                    float u = s / (float)rCount;
                    float theta = u * Mathf.PI * 2f;
                    int idx = p * ringVerts + s;
                    verts[idx] = new Vector3(Mathf.Cos(theta) * r, Mathf.Sin(theta) * r * flattenY, z);
                    uvs[idx] = new Vector2(u, v);
                }
            }

            int[] tris = new int[(totalRings - 1) * rCount * 6];
            int ti = 0;
            for (int p = 0; p < totalRings - 1; p++)
            {
                int rowA = p * ringVerts;
                int rowB = (p + 1) * ringVerts;
                for (int s = 0; s < rCount; s++)
                {
                    int a = rowA + s;
                    int b = rowA + s + 1;
                    int c = rowB + s;
                    int d = rowB + s + 1;

                    tris[ti++] = a;
                    tris[ti++] = b;
                    tris[ti++] = c;

                    tris[ti++] = b;
                    tris[ti++] = d;
                    tris[ti++] = c;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private Transform ResolveCameraTransform()
        {
            if (referenceCamera != null)
            {
                return referenceCamera;
            }

            Camera selfCam = GetComponent<Camera>();
            if (selfCam != null)
            {
                referenceCamera = selfCam.transform;
                return referenceCamera;
            }

            Camera parentCam = GetComponentInParent<Camera>();
            if (parentCam != null)
            {
                referenceCamera = parentCam.transform;
                return referenceCamera;
            }

            Camera childCam = GetComponentInChildren<Camera>();
            if (childCam != null)
            {
                referenceCamera = childCam.transform;
                return referenceCamera;
            }

            if (Camera.main != null)
            {
                return Camera.main.transform;
            }

            return transform;
        }

        private static Transform CreateEmpty(string name, Transform parent, Vector3 localPos, Quaternion localRot)
        {
            GameObject go = new GameObject(name);
            Transform tr = go.transform;
            tr.SetParent(parent, false);
            tr.localPosition = localPos;
            tr.localRotation = localRot;
            tr.localScale = Vector3.one;
            return tr;
        }

        private static Renderer CreateCustomMeshPart(
            string name,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Mesh mesh,
            Material material)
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
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
            return mr;
        }

        private static Renderer CreateVisualPart(
            string name,
            PrimitiveType primitiveType,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Material material)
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
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = true;
            }

            return renderer;
        }

        private static Material CreateMaterial(string name, Color color, float metallic, float smoothness)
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
            if (mat.HasProperty(MetallicProp))
            {
                mat.SetFloat(MetallicProp, metallic);
            }
            if (mat.HasProperty(SmoothnessProp))
            {
                mat.SetFloat(SmoothnessProp, smoothness);
            }
            if (mat.HasProperty(GlossinessProp))
            {
                mat.SetFloat(GlossinessProp, smoothness);
            }

            return mat;
        }

        private static Material CreateTransparentMaterial(string name, Color color, float smoothness)
        {
            Material mat = CreateMaterial(name, color, 0f, smoothness);
            if (mat.HasProperty(SurfaceProp))
            {
                mat.SetFloat(SurfaceProp, 1f);
                if (mat.HasProperty(BlendProp)) mat.SetFloat(BlendProp, 0f);
                if (mat.HasProperty(SrcBlendProp)) mat.SetInt(SrcBlendProp, (int)BlendMode.SrcAlpha);
                if (mat.HasProperty(DstBlendProp)) mat.SetInt(DstBlendProp, (int)BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty(ZWriteProp)) mat.SetInt(ZWriteProp, 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            return mat;
        }
    }
}
