using PRJ3.Scooter;
using UnityEngine;
using UnityEngine.Rendering;

namespace PRJ3.Player
{
    /// <summary>
    /// Procedural minimalist 3D first-person left & right arms + hands with analytical 2-bone IK.
    /// Grips scooter handlebars tightly during riding, twists right hand on throttle, and squeezes left fingers on brake.
    /// </summary>
    public class FirstPersonHandsRig : MonoBehaviour
    {
        [Header("Camera & Proportions")]
        [SerializeField] private Transform referenceCamera;
        [SerializeField] private float upperArmLength = 0.40f;
        [SerializeField] private float forearmLength = 0.38f;

        [Header("Styling")]
        [SerializeField] private Color skinColor = new Color(0.89f, 0.70f, 0.57f, 1f);
        [SerializeField] private Color sleeveColor = new Color(0.16f, 0.18f, 0.22f, 1f);
        [SerializeField] private Color cuffColor = new Color(0.24f, 0.27f, 0.32f, 1f);

        private sealed class ArmVisual
        {
            public Transform Root;
            public Transform UpperArm;
            public Transform Forearm;
            public Transform HandRoot;
            public Transform WristAttachPoint;
            public Transform BrakeFingersPivot;
            public Quaternion BrakeFingersBaseRot;
        }

        private Transform _armsRoot;
        private ArmVisual _leftArm;
        private ArmVisual _rightArm;
        private bool _built;

        private float _smoothedThrottle;
        private float _smoothedBrake;

        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");
        private static readonly int SmoothnessProp = Shader.PropertyToID("_Smoothness");
        private static readonly int GlossinessProp = Shader.PropertyToID("_Glossiness");
        private static readonly int MetallicProp = Shader.PropertyToID("_Metallic");

        private void Awake()
        {
            EnsureBuilt();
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
        /// Positions both hands naturally near the lower-left and lower-right edges of camera view with subtle walking sway.
        /// </summary>
        public void SetWalkingPose(float moveSpeedNormalized, float time)
        {
            EnsureBuilt();
            Transform cam = ResolveCameraTransform();
            if (cam == null || _armsRoot == null || !_armsRoot.gameObject.activeSelf)
            {
                return;
            }

            float speed = Mathf.Clamp01(moveSpeedNormalized);
            float walkCycle = time * 7.2f;
            float idleBreath = Mathf.Sin(time * 2.1f) * 0.006f;

            float swayY = Mathf.Abs(Mathf.Sin(walkCycle)) * 0.022f * speed;
            float swayZ = Mathf.Sin(walkCycle) * 0.038f * speed;
            float swayX = Mathf.Cos(walkCycle) * 0.012f * speed;

            // Reset riding finger/throttle animations smoothly
            float dt = Time.deltaTime;
            float decay = 1f - Mathf.Exp(-14f * dt);
            _smoothedThrottle = Mathf.Lerp(_smoothedThrottle, 0f, decay);
            _smoothedBrake = Mathf.Lerp(_smoothedBrake, 0f, decay);

            if (_leftArm.BrakeFingersPivot != null)
            {
                _leftArm.BrakeFingersPivot.localRotation = _leftArm.BrakeFingersBaseRot;
            }

            // Left hand & arm (lower-left corner, unobtrusive)
            Vector3 leftHandWorld = cam.TransformPoint(new Vector3(-0.30f + swayX, -0.34f + idleBreath + swayY, 0.44f + swayZ));
            Quaternion leftHandRot = cam.rotation * Quaternion.Euler(14f - swayZ * 140f, 16f, -12f);
            _leftArm.HandRoot.SetPositionAndRotation(leftHandWorld, leftHandRot);

            Vector3 leftShoulder = cam.TransformPoint(new Vector3(-0.26f, -0.32f, -0.05f));
            Vector3 leftPole = cam.TransformPoint(new Vector3(-0.56f, -0.50f, 0.16f));
            SolveTwoBoneArmIK(_leftArm, leftShoulder, _leftArm.WristAttachPoint.position, leftPole);

            // Right hand & arm (lower-right corner, opposite walk phase)
            Vector3 rightHandWorld = cam.TransformPoint(new Vector3(0.30f - swayX, -0.34f + idleBreath + swayY, 0.44f - swayZ));
            Quaternion rightHandRot = cam.rotation * Quaternion.Euler(14f + swayZ * 140f, -16f, 12f);
            _rightArm.HandRoot.SetPositionAndRotation(rightHandWorld, rightHandRot);

            Vector3 rightShoulder = cam.TransformPoint(new Vector3(0.26f, -0.32f, -0.05f));
            Vector3 rightPole = cam.TransformPoint(new Vector3(0.56f, -0.50f, 0.16f));
            SolveTwoBoneArmIK(_rightArm, rightShoulder, _rightArm.WristAttachPoint.position, rightPole);
        }

        /// <summary>
        /// Locks both hands directly onto the scooter's handlebar grips with visible throttle twist, brake finger squeeze,
        /// and analytical 2-bone arm IK. Call in LateUpdate after camera and scooter visuals have updated.
        /// </summary>
        public void SetRidingPose(ScooterRigRefs scooterRig, float steer, float throttle, float brake)
        {
            EnsureBuilt();
            Transform cam = ResolveCameraTransform();
            if (cam == null || scooterRig == null || scooterRig.LeftHandGrip == null || scooterRig.RightHandGrip == null)
            {
                return;
            }

            if (_armsRoot != null && !_armsRoot.gameObject.activeSelf)
            {
                _armsRoot.gameObject.SetActive(true);
            }

            float dt = Time.deltaTime;
            float smooth = 1f - Mathf.Exp(-20f * dt);
            _smoothedThrottle = Mathf.Lerp(_smoothedThrottle, Mathf.Clamp01(throttle), smooth);
            _smoothedBrake = Mathf.Lerp(_smoothedBrake, Mathf.Clamp01(brake), smooth);

            // Compute world-space shoulder anchors relative to rider camera
            // Subtle torso shift with steering keeps reach effortless at full lock
            float steerShift = Mathf.Clamp(steer, -1f, 1f) * 0.025f;
            Vector3 leftShoulder = cam.TransformPoint(new Vector3(-0.26f + steerShift, -0.28f, -0.05f));
            Vector3 rightShoulder = cam.TransformPoint(new Vector3(0.26f + steerShift, -0.28f, -0.05f));

            // Elbow pole hints outward and slightly downward so elbows never clip camera or chest
            Vector3 leftPole = cam.TransformPoint(new Vector3(-0.56f, -0.44f, 0.18f));
            Vector3 rightPole = cam.TransformPoint(new Vector3(0.56f, -0.44f, 0.18f));

            // --- LEFT HAND: firmly wrapped on LeftHandGrip + visible index/middle brake finger squeeze ---
            Transform leftGrip = scooterRig.LeftHandGrip;
            // HandRoot origin sits at the grip centerline so palm & fingers wrap cleanly around the rubber grip
            Quaternion leftHandWorldRot = leftGrip.rotation * Quaternion.Euler(4f, 5f, -5f);
            _leftArm.HandRoot.SetPositionAndRotation(leftGrip.position, leftHandWorldRot);

            if (_leftArm.BrakeFingersPivot != null)
            {
                // Squeeze left index & middle fingers visibly around the left brake lever
                // Base poise reaches slightly toward lever; braking curls fingers inward by +28 deg
                float fingerCurlDeg = _smoothedBrake * 28f;
                _leftArm.BrakeFingersPivot.localRotation = _leftArm.BrakeFingersBaseRot * Quaternion.Euler(fingerCurlDeg, 0f, 0f);
            }

            SolveTwoBoneArmIK(_leftArm, leftShoulder, _leftArm.WristAttachPoint.position, leftPole);

            // --- RIGHT HAND: firmly wrapped on RightHandGrip + visible 34-deg backward throttle twist ---
            Transform rightGrip = scooterRig.RightHandGrip;
            // Negative X rotation in Unity left-handed space rolls knuckles & grip BACKWARD toward the rider
            Quaternion throttleTwist = Quaternion.Euler(-_smoothedThrottle * 34f, 0f, 0f);
            Quaternion rightHandWorldRot = rightGrip.rotation * throttleTwist * Quaternion.Euler(4f, -5f, 5f);
            _rightArm.HandRoot.SetPositionAndRotation(rightGrip.position, rightHandWorldRot);

            SolveTwoBoneArmIK(_rightArm, rightShoulder, _rightArm.WristAttachPoint.position, rightPole);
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

            // If extreme full-lock + free-look exceeds arm reach, naturally protract the shoulder forward
            // so the hand stays 100% locked onto the handlebar grip with zero detachment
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

            // Orthogonal bend axis toward elbow pole hint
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

            // Position and orient upper arm segment (shoulder -> elbow)
            PositionBoneSegment(arm.UpperArm, shoulderPos, elbowPos, bendDir);

            // Position and orient forearm segment (elbow -> wrist)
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

            Material skinMat = CreateMaterial("FPS_Skin", skinColor, 0.0f, 0.28f);
            Material sleeveMat = CreateMaterial("FPS_Sleeve", sleeveColor, 0.04f, 0.18f);
            Material cuffMat = CreateMaterial("FPS_Cuff", cuffColor, 0.05f, 0.24f);

            GameObject rootGo = new GameObject("FirstPersonArmsRoot");
            _armsRoot = rootGo.transform;
            _armsRoot.SetParent(transform, false);
            _armsRoot.localPosition = Vector3.zero;
            _armsRoot.localRotation = Quaternion.identity;

            float l1 = Mathf.Max(0.15f, upperArmLength);
            float l2 = Mathf.Max(0.15f, forearmLength);
            _leftArm = BuildArm("LeftArm", -1f, l1, l2, _armsRoot, skinMat, sleeveMat, cuffMat);
            _rightArm = BuildArm("RightArm", 1f, l1, l2, _armsRoot, skinMat, sleeveMat, cuffMat);

            _built = true;
        }

        private static ArmVisual BuildArm(
            string name,
            float sideSign,
            float l1,
            float l2,
            Transform parent,
            Material skinMat,
            Material sleeveMat,
            Material cuffMat)
        {
            ArmVisual arm = new ArmVisual();
            arm.Root = CreateEmpty(name, parent, Vector3.zero, Quaternion.identity);

            // --- UPPER ARM (spans exact length l1 along local +Z with isotropic proportions) ---
            arm.UpperArm = CreateEmpty("UpperArm", arm.Root, Vector3.zero, Quaternion.identity);
            CreateVisualPart("UpperSleeve", PrimitiveType.Capsule, arm.UpperArm, new Vector3(0f, 0f, l1 * 0.5f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.088f, l1 * 0.52f, 0.088f), sleeveMat);
            CreateVisualPart("ElbowJoint", PrimitiveType.Sphere, arm.UpperArm, new Vector3(0f, 0f, l1), Quaternion.identity, new Vector3(0.078f, 0.078f, 0.078f), sleeveMat);

            // --- FOREARM (spans exact length l2 along local +Z with isotropic proportions) ---
            arm.Forearm = CreateEmpty("Forearm", arm.Root, Vector3.zero, Quaternion.identity);
            CreateVisualPart("ForearmSleeve", PrimitiveType.Capsule, arm.Forearm, new Vector3(0f, 0f, l2 * 0.44f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.074f, l2 * 0.46f, 0.074f), sleeveMat);
            CreateVisualPart("WristCuff", PrimitiveType.Cylinder, arm.Forearm, new Vector3(0f, 0f, l2 * 0.86f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.068f, 0.022f, 0.068f), cuffMat);
            CreateVisualPart("WristSkin", PrimitiveType.Cylinder, arm.Forearm, new Vector3(0f, 0f, l2 * 0.96f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.056f, 0.022f, 0.056f), skinMat);

            // --- HAND (origin = handlebar grip centerline so grip sits snugly inside curled hand) ---
            arm.HandRoot = CreateEmpty("HandRoot", arm.Root, Vector3.zero, Quaternion.identity);

            // Wrist attach point sits behind palm so forearm connects seamlessly into hand
            arm.WristAttachPoint = CreateEmpty("WristAttachPoint", arm.HandRoot, new Vector3(0f, 0.016f, -0.074f), Quaternion.identity);

            // Palm & back of hand resting snugly over top-rear of grip
            CreateVisualPart("Palm", PrimitiveType.Cube, arm.HandRoot, new Vector3(0f, 0.025f, -0.020f), Quaternion.Euler(14f, 0f, 0f), new Vector3(0.082f, 0.028f, 0.082f), skinMat);
            CreateVisualPart("KnuckleBridge", PrimitiveType.Capsule, arm.HandRoot, new Vector3(0f, 0.026f, 0.018f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.028f, 0.042f, 0.028f), skinMat);

            // Thumb wrapping inward (-sideSign is toward scooter centerline) and under grip
            float inward = -sideSign;
            CreateVisualPart("ThumbProximal", PrimitiveType.Capsule, arm.HandRoot, new Vector3(inward * 0.044f, 0.008f, -0.016f), Quaternion.Euler(48f, -inward * 24f, inward * 28f), new Vector3(0.022f, 0.028f, 0.022f), skinMat);
            CreateVisualPart("ThumbDistal", PrimitiveType.Capsule, arm.HandRoot, new Vector3(inward * 0.036f, -0.014f, 0.006f), Quaternion.Euler(78f, -inward * 35f, inward * 18f), new Vector3(0.019f, 0.022f, 0.019f), skinMat);

            if (sideSign < 0f)
            {
                // LEFT HAND:
                // Outer fingers (ring + pinky on -X side) stay tightly wrapped around the grip
                CreateVisualPart("OuterFingersUpper", PrimitiveType.Cube, arm.HandRoot, new Vector3(-0.020f, 0.010f, 0.028f), Quaternion.Euler(58f, 0f, 0f), new Vector3(0.038f, 0.022f, 0.038f), skinMat);
                CreateVisualPart("OuterFingersLower", PrimitiveType.Cube, arm.HandRoot, new Vector3(-0.020f, -0.015f, 0.022f), Quaternion.Euler(126f, 0f, 0f), new Vector3(0.036f, 0.019f, 0.034f), skinMat);

                // Inner fingers (index + middle on +X side) pivot visibly forward/inward to squeeze the left brake lever!
                Quaternion brakeBaseRot = Quaternion.Euler(-22f, 0f, 0f);
                arm.BrakeFingersPivot = CreateEmpty("LeftBrakeFingersPivot", arm.HandRoot, new Vector3(0.021f, 0.025f, 0.020f), brakeBaseRot);
                arm.BrakeFingersBaseRot = brakeBaseRot;

                CreateVisualPart("IndexFingerBase", PrimitiveType.Capsule, arm.BrakeFingersPivot, new Vector3(0.010f, -0.002f, 0.024f), Quaternion.Euler(82f, 0f, 0f), new Vector3(0.018f, 0.026f, 0.018f), skinMat);
                CreateVisualPart("IndexFingerTip", PrimitiveType.Capsule, arm.BrakeFingersPivot, new Vector3(0.010f, -0.017f, 0.046f), Quaternion.Euler(130f, 0f, 0f), new Vector3(0.016f, 0.022f, 0.016f), skinMat);

                CreateVisualPart("MiddleFingerBase", PrimitiveType.Capsule, arm.BrakeFingersPivot, new Vector3(-0.010f, -0.002f, 0.026f), Quaternion.Euler(82f, 0f, 0f), new Vector3(0.018f, 0.028f, 0.018f), skinMat);
                CreateVisualPart("MiddleFingerTip", PrimitiveType.Capsule, arm.BrakeFingersPivot, new Vector3(-0.010f, -0.018f, 0.049f), Quaternion.Euler(132f, 0f, 0f), new Vector3(0.016f, 0.023f, 0.016f), skinMat);
            }
            else
            {
                // RIGHT HAND:
                // Full curled fingers gripping the twist throttle cleanly
                CreateVisualPart("CurledFingersUpper", PrimitiveType.Cube, arm.HandRoot, new Vector3(0f, 0.010f, 0.029f), Quaternion.Euler(60f, 0f, 0f), new Vector3(0.078f, 0.022f, 0.040f), skinMat);
                CreateVisualPart("CurledFingersLower", PrimitiveType.Cube, arm.HandRoot, new Vector3(0f, -0.016f, 0.022f), Quaternion.Euler(128f, 0f, 0f), new Vector3(0.074f, 0.019f, 0.036f), skinMat);
                // Subtle finger separation grooves via slight rounded index ridge
                CreateVisualPart("IndexKnuckle", PrimitiveType.Sphere, arm.HandRoot, new Vector3(-0.028f, 0.027f, 0.019f), Quaternion.identity, new Vector3(0.022f, 0.022f, 0.022f), skinMat);
            }

            return arm;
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
    }
}
