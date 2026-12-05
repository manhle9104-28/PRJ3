using System;
using PRJ3.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace PRJ3.Simulator
{
    /// <summary>
    /// Lightweight, mobile-friendly real planar Reflection Mirror placed on the bathroom mirror mesh
    /// in the Phú Đô Floor 4 room. Renders a throttled (~24 FPS) 256x256 RenderTexture via an explicitly
    /// disabled child Camera ONLY when the local player is within 5.5m and in front of the mirror plane,
    /// temporarily revealing the local player's third-person body visual during the single manual render call.
    /// </summary>
    public class BathroomMirrorController : MonoBehaviour
    {
        private const string MirrorCameraObjectName = "BathroomMirrorCamera";
        private const string MirrorQuadObjectName = "MirrorReflectionQuad";
        private const int TextureResolution = 256;

        private static readonly int BaseMapProp = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexProp = Shader.PropertyToID("_MainTex");
        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");

        [Header("Mirror Reflection Settings")]
        [SerializeField] private float maxRenderDistance = 5.5f;
        [SerializeField] private float updateIntervalSeconds = 0.042f; // ~24 FPS mobile-friendly throttle
        [SerializeField] private float clipPlaneOffset = 0.035f;
        [SerializeField] private float farClipPlane = 32f;

        [Tooltip("Optional local-space front normal override. Leave (0,0,0) to auto-detect from Quad or thin Cube mirror mesh.")]
        [SerializeField] private Vector3 localFrontNormal = Vector3.zero;

        public RenderTexture MirrorRenderTexture => _renderTexture;
        public Camera MirrorCamera => _mirrorCamera;
        public int RenderCount { get; private set; }
        public bool IsActiveInRange { get; private set; }

        private RenderTexture _renderTexture;
        private Camera _mirrorCamera;
        private Material _mirrorMaterial;
        private Renderer _mirrorSurfaceRenderer;
        private Mesh _generatedQuadMesh;
        private Vector3 _resolvedLocalNormal = Vector3.back;
        private float _mirrorWidth = 0.84f;
        private float _mirrorHeight = 0.92f;
        private float _nextRenderTime;
        private bool _initialized;

        private void Awake()
        {
            if (Application.isPlaying)
            {
                InitializeMirror();
            }
        }

        private void OnEnable()
        {
            if (Application.isPlaying && !_initialized)
            {
                InitializeMirror();
            }
        }

        private void OnDestroy()
        {
            if (_mirrorCamera != null)
            {
                _mirrorCamera.targetTexture = null;
            }

            if (_renderTexture != null)
            {
                _renderTexture.Release();
                Destroy(_renderTexture);
                _renderTexture = null;
            }

            if (_mirrorMaterial != null)
            {
                Destroy(_mirrorMaterial);
                _mirrorMaterial = null;
            }

            if (_generatedQuadMesh != null)
            {
                Destroy(_generatedQuadMesh);
                _generatedQuadMesh = null;
            }

            _initialized = false;
        }

        /// <summary>
        /// Explicitly sets the local-space front-facing normal of the mirror surface.
        /// </summary>
        public void ConfigureFacingNormal(Vector3 localNormal)
        {
            if (localNormal.sqrMagnitude > 0.001f)
            {
                localFrontNormal = localNormal.normalized;
                _resolvedLocalNormal = localFrontNormal;
            }
        }

        /// <summary>
        /// Forces an immediate reflection render if the local player is in range and in front of the mirror
        /// (useful for Play Mode verification).
        /// </summary>
        public void ForceRenderNow()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (!_initialized)
            {
                InitializeMirror();
            }

            _nextRenderTime = 0f;
            TryUpdateReflection(forceImmediate: true);
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (!_initialized)
            {
                InitializeMirror();
            }

            TryUpdateReflection(forceImmediate: false);
        }

        private void InitializeMirror()
        {
            if (_initialized)
            {
                return;
            }

            _renderTexture = new RenderTexture(TextureResolution, TextureResolution, 16, RenderTextureFormat.ARGB32)
            {
                name = "BathroomMirrorRT_256",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false
            };
            _renderTexture.Create();

            _mirrorMaterial = CreateMirrorSurfaceMaterial(_renderTexture);

            SetupMirrorSurfaceAndNormal();
            SetupMirrorCamera();

            _initialized = true;
        }

        private void SetupMirrorSurfaceAndNormal()
        {
            MeshFilter mf = GetComponent<MeshFilter>();
            Renderer selfRenderer = GetComponent<Renderer>();
            string meshName = mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : string.Empty;

            bool isQuad = meshName.IndexOf("Quad", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isPlane = meshName.IndexOf("Plane", StringComparison.OrdinalIgnoreCase) >= 0;
            Vector3 lossy = transform.lossyScale;

            if (isQuad && selfRenderer != null)
            {
                // Built-in Unity Quad faces -Z with upright UVs (0..1, 0..1)
                _resolvedLocalNormal = localFrontNormal.sqrMagnitude > 0.01f
                    ? localFrontNormal.normalized
                    : Vector3.back;
                _mirrorWidth = Mathf.Max(0.2f, Mathf.Abs(lossy.x));
                _mirrorHeight = Mathf.Max(0.2f, Mathf.Abs(lossy.y));
                _mirrorSurfaceRenderer = selfRenderer;
                _mirrorSurfaceRenderer.sharedMaterial = _mirrorMaterial;
                return;
            }

            if (isPlane && selfRenderer != null)
            {
                _resolvedLocalNormal = localFrontNormal.sqrMagnitude > 0.01f
                    ? localFrontNormal.normalized
                    : Vector3.up;
                _mirrorWidth = Mathf.Max(0.2f, Mathf.Abs(lossy.x) * 10f);
                _mirrorHeight = Mathf.Max(0.2f, Mathf.Abs(lossy.z) * 10f);
                _mirrorSurfaceRenderer = selfRenderer;
                _mirrorSurfaceRenderer.sharedMaterial = _mirrorMaterial;
                return;
            }

            // Cube or custom box mirror (e.g. CreateBox("Mirror", ..., scale (0.03, 0.92, 0.84))):
            // Auto-detect thinnest local axis and spawn an upright front-facing reflection Quad flush on the front face
            // so horizontal UV mirroring is guaranteed upright regardless of Unity Cube UV orientation or non-uniform scale.
            float sx = Mathf.Abs(lossy.x);
            float sy = Mathf.Abs(lossy.y);
            float sz = Mathf.Abs(lossy.z);

            if (localFrontNormal.sqrMagnitude > 0.01f)
            {
                _resolvedLocalNormal = localFrontNormal.normalized;
            }
            else if (sx <= sy && sx <= sz)
            {
                // Thin along X (wall-mounted mirror on East/West wall): face back toward parent interior center
                float sign = transform.localPosition.x >= 0f ? -1f : 1f;
                _resolvedLocalNormal = new Vector3(sign, 0f, 0f);
            }
            else if (sz <= sx && sz <= sy)
            {
                // Thin along Z (wall-mounted mirror on North/South wall)
                float sign = transform.localPosition.z >= 0f ? -1f : 1f;
                _resolvedLocalNormal = new Vector3(0f, 0f, sign);
            }
            else
            {
                _resolvedLocalNormal = Vector3.back;
            }

            Vector3 worldNormal = transform.TransformDirection(_resolvedLocalNormal).normalized;
            Vector3 worldUp = Vector3.ProjectOnPlane(Vector3.up, worldNormal);
            if (worldUp.sqrMagnitude < 0.001f)
            {
                worldUp = transform.up;
            }
            worldUp.Normalize();
            Vector3 viewerRight = Vector3.Cross(worldNormal, worldUp).normalized;

            // Measure physical mirror surface width & height along viewerRight and worldUp
            Vector3 axisX = transform.right * (sx * 0.5f);
            Vector3 axisY = transform.up * (sy * 0.5f);
            Vector3 axisZ = transform.forward * (sz * 0.5f);

            float halfWidth = Mathf.Abs(Vector3.Dot(axisX, viewerRight))
                            + Mathf.Abs(Vector3.Dot(axisY, viewerRight))
                            + Mathf.Abs(Vector3.Dot(axisZ, viewerRight));
            float halfHeight = Mathf.Abs(Vector3.Dot(axisX, worldUp))
                             + Mathf.Abs(Vector3.Dot(axisY, worldUp))
                             + Mathf.Abs(Vector3.Dot(axisZ, worldUp));
            float halfDepth = Mathf.Abs(Vector3.Dot(axisX, worldNormal))
                            + Mathf.Abs(Vector3.Dot(axisY, worldNormal))
                            + Mathf.Abs(Vector3.Dot(axisZ, worldNormal));

            _mirrorWidth = Mathf.Max(0.2f, halfWidth * 2f);
            _mirrorHeight = Mathf.Max(0.2f, halfHeight * 2f);

            Transform existingQuad = transform.Find(MirrorQuadObjectName);
            if (existingQuad != null)
            {
                Destroy(existingQuad.gameObject);
            }

            GameObject quadGo = new GameObject(MirrorQuadObjectName);
            quadGo.layer = gameObject.layer;
            quadGo.transform.SetParent(transform, false);
            quadGo.transform.localPosition = Vector3.zero;
            quadGo.transform.localRotation = Quaternion.identity;
            quadGo.transform.localScale = Vector3.one;

            // Build exact 4-vertex upright reflection quad flush (+3mm) in front of the mirror cube face
            Vector3 faceCenterWorld = transform.position + worldNormal * (halfDepth + 0.003f);
            float insetW = Mathf.Max(0.05f, halfWidth * 0.99f);
            float insetH = Mathf.Max(0.05f, halfHeight * 0.99f);

            Vector3 wBL = faceCenterWorld - viewerRight * insetW - worldUp * insetH;
            Vector3 wBR = faceCenterWorld + viewerRight * insetW - worldUp * insetH;
            Vector3 wTR = faceCenterWorld + viewerRight * insetW + worldUp * insetH;
            Vector3 wTL = faceCenterWorld - viewerRight * insetW + worldUp * insetH;

            _generatedQuadMesh = new Mesh { name = "BathroomMirrorQuadMesh" };
            _generatedQuadMesh.vertices = new[]
            {
                transform.InverseTransformPoint(wBL),
                transform.InverseTransformPoint(wBR),
                transform.InverseTransformPoint(wTR),
                transform.InverseTransformPoint(wTL)
            };
            _generatedQuadMesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            _generatedQuadMesh.triangles = new[] { 0, 3, 2, 0, 2, 1 };
            _generatedQuadMesh.RecalculateNormals();
            _generatedQuadMesh.RecalculateBounds();

            MeshFilter quadMf = quadGo.AddComponent<MeshFilter>();
            quadMf.sharedMesh = _generatedQuadMesh;

            MeshRenderer quadMr = quadGo.AddComponent<MeshRenderer>();
            quadMr.sharedMaterial = _mirrorMaterial;
            quadMr.shadowCastingMode = ShadowCastingMode.Off;
            quadMr.receiveShadows = false;

            _mirrorSurfaceRenderer = quadMr;
        }

        private void SetupMirrorCamera()
        {
            Transform existing = transform.Find(MirrorCameraObjectName);
            if (existing != null)
            {
                _mirrorCamera = existing.GetComponent<Camera>();
            }

            if (_mirrorCamera == null)
            {
                GameObject camGo = new GameObject(MirrorCameraObjectName);
                camGo.transform.SetParent(transform, false);
                camGo.transform.localPosition = Vector3.zero;
                camGo.transform.localRotation = Quaternion.identity;
                _mirrorCamera = camGo.AddComponent<Camera>();
            }

            // Disabled so Unity NEVER auto-renders this camera every frame (manual throttled Render() only)
            _mirrorCamera.enabled = false;
            _mirrorCamera.targetTexture = _renderTexture;
            _mirrorCamera.nearClipPlane = 0.06f;
            _mirrorCamera.farClipPlane = Mathf.Max(8f, farClipPlane);
            _mirrorCamera.allowHDR = false;
            _mirrorCamera.allowMSAA = false;
            _mirrorCamera.clearFlags = CameraClearFlags.SolidColor;
            _mirrorCamera.backgroundColor = new Color(0.76f, 0.81f, 0.86f, 1f);
            _mirrorCamera.depth = -10f;
        }

        private void TryUpdateReflection(bool forceImmediate)
        {
            if (_mirrorCamera == null || _renderTexture == null)
            {
                IsActiveInRange = false;
                return;
            }

            NetworkPlayerController localPlayer = NetworkPlayerController.LocalInstance;
            if (localPlayer == null)
            {
                IsActiveInRange = false;
                return;
            }

            Camera playerCam = localPlayer.FirstPersonCamera != null ? localPlayer.FirstPersonCamera : Camera.main;
            if (playerCam == null)
            {
                IsActiveInRange = false;
                return;
            }

            Vector3 mirrorPos = transform.position;
            Vector3 planeNormal = transform.TransformDirection(_resolvedLocalNormal).normalized;
            Vector3 camPos = playerCam.transform.position;
            Vector3 toCam = camPos - mirrorPos;

            float maxDist = Mathf.Max(0.5f, maxRenderDistance);
            if (toCam.sqrMagnitude > maxDist * maxDist)
            {
                IsActiveInRange = false;
                return;
            }

            float distToPlane = Vector3.Dot(toCam, planeNormal);
            if (distToPlane <= 0.02f)
            {
                IsActiveInRange = false;
                return;
            }

            IsActiveInRange = true;

            if (!forceImmediate && Time.time < _nextRenderTime)
            {
                return;
            }

            _nextRenderTime = Time.time + Mathf.Max(0.016f, updateIntervalSeconds);

            // Compute exact reflected eye position across the mirror plane
            Vector3 reflectedPos = camPos - (2f * distToPlane) * planeNormal;

            // Aim from reflected eye through mirror center with upright mirror frame so parallax & framing match a real mirror
            Vector3 mirrorUp = Vector3.ProjectOnPlane(Vector3.up, planeNormal);
            if (mirrorUp.sqrMagnitude < 0.001f)
            {
                mirrorUp = Vector3.Reflect(playerCam.transform.up, planeNormal);
            }
            mirrorUp.Normalize();

            Vector3 lookThroughMirror = mirrorPos - reflectedPos;
            float distToCenter = lookThroughMirror.magnitude;
            if (distToCenter < 0.02f)
            {
                lookThroughMirror = planeNormal;
                distToCenter = 0.25f;
            }

            _mirrorCamera.transform.SetPositionAndRotation(
                reflectedPos,
                Quaternion.LookRotation(lookThroughMirror.normalized, mirrorUp));

            // Match mirror rectangle FOV & aspect ratio so reflected proportions stay undistorted
            float targetFov = 2f * Mathf.Atan(_mirrorHeight / Mathf.Max(0.15f, 2f * distToCenter)) * Mathf.Rad2Deg;
            _mirrorCamera.fieldOfView = Mathf.Clamp(targetFov, 28f, 68f);
            _mirrorCamera.aspect = Mathf.Clamp(_mirrorWidth / Mathf.Max(0.1f, _mirrorHeight), 0.4f, 2.5f);
            _mirrorCamera.nearClipPlane = 0.06f;
            _mirrorCamera.ResetProjectionMatrix();

            // Apply oblique near clip plane right along the mirror glass so walls behind the mirror never occlude the view
            if (distToPlane > 0.12f)
            {
                Vector4 clipPlane = CameraSpacePlane(_mirrorCamera, mirrorPos, planeNormal, clipPlaneOffset);
                _mirrorCamera.projectionMatrix = _mirrorCamera.CalculateObliqueMatrix(clipPlane);
            }
            else
            {
                _mirrorCamera.nearClipPlane = Mathf.Max(0.05f, distToPlane + clipPlaneOffset);
            }

            // Temporarily show local player's 3rd-person body ONLY for this single reflection render pass
            GameObject bodyObj = localPlayer.ThirdPersonVisualObject;
            bool wasBodyActive = bodyObj != null && bodyObj.activeSelf;
            if (bodyObj != null && !wasBodyActive)
            {
                localPlayer.SetMirrorBodyPreview(true);
            }

            bool wasMirrorRendererEnabled = _mirrorSurfaceRenderer != null && _mirrorSurfaceRenderer.enabled;
            if (_mirrorSurfaceRenderer != null)
            {
                _mirrorSurfaceRenderer.enabled = false;
            }

            try
            {
                _mirrorCamera.Render();
                RenderCount++;
            }
            finally
            {
                if (_mirrorSurfaceRenderer != null)
                {
                    _mirrorSurfaceRenderer.enabled = wasMirrorRendererEnabled;
                }

                if (bodyObj != null)
                {
                    localPlayer.SetMirrorBodyPreview(wasBodyActive);
                }
            }
        }

        private static Vector4 CameraSpacePlane(Camera cam, Vector3 worldPos, Vector3 worldNormal, float offset)
        {
            Vector3 offsetPos = worldPos + worldNormal * offset;
            Matrix4x4 worldToCam = cam.worldToCameraMatrix;
            Vector3 cPos = worldToCam.MultiplyPoint(offsetPos);
            Vector3 cNormal = worldToCam.MultiplyVector(worldNormal).normalized;
            return new Vector4(cNormal.x, cNormal.y, cNormal.z, -Vector3.Dot(cPos, cNormal));
        }

        private static Material CreateMirrorSurfaceMaterial(RenderTexture rt)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Unlit/Texture")
                         ?? Shader.Find("Standard");

            Material mat = new Material(shader) { name = "BathroomMirrorSurfaceMat" };
            Color tint = new Color(0.95f, 0.98f, 1.0f, 1f);
            Vector2 mirrorScale = new Vector2(-1f, 1f);
            Vector2 mirrorOffset = new Vector2(1f, 0f);

            mat.mainTexture = rt;
            mat.mainTextureScale = mirrorScale;
            mat.mainTextureOffset = mirrorOffset;

            if (mat.HasProperty(BaseMapProp))
            {
                mat.SetTexture(BaseMapProp, rt);
                mat.SetTextureScale(BaseMapProp, mirrorScale);
                mat.SetTextureOffset(BaseMapProp, mirrorOffset);
            }

            if (mat.HasProperty(MainTexProp))
            {
                mat.SetTexture(MainTexProp, rt);
                mat.SetTextureScale(MainTexProp, mirrorScale);
                mat.SetTextureOffset(MainTexProp, mirrorOffset);
            }

            if (mat.HasProperty(BaseColorProp))
            {
                mat.SetColor(BaseColorProp, tint);
            }

            if (mat.HasProperty(ColorProp))
            {
                mat.SetColor(ColorProp, tint);
            }

            return mat;
        }
    }
}
