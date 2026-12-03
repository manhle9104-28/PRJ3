using UnityEngine;

namespace PRJ3.Scooter
{
    /// <summary>
    /// Holds transform and renderer references for a procedurally constructed minimalist motor scooter.
    /// Kept in its own file so Unity serializes the script reference cleanly on prefabs and scene instances.
    /// </summary>
    public class ScooterRigRefs : MonoBehaviour
    {
        public Transform BodyVisualRoot;
        public Transform HandlebarPivot;
        public Transform LeftHandGrip;
        public Transform RightHandGrip;
        public Transform ThrottleGripVisual;
        public Transform LeftBrakeLeverPivot;
        public Transform RightBrakeLeverPivot;
        public Transform FrontWheel;
        public Transform RearWheel;
        public Transform SeatPoint;
        public Transform FirstPersonEyeAnchor;
        public Transform DismountPointLeft;
        public Transform DismountPointRight;
        public Renderer BodyPaintRenderer;

        // Optional visual accents driven by NetworkScooter
        public Renderer[] AdditionalPaintRenderers;
        public Transform DashSpeedBarFill;
        public Renderer TaillightRenderer;
    }
}
