using UnityEngine;

namespace EchoMaze
{
    public enum CreaturePose
    {
        Idle,
        Walk,
        Hunt,
        Watch
    }

    /// <summary>
    /// Procedural low-cost animation and visibility-mode controller for the void-black gaunt creature.
    /// Mode A (Invisible Presence): renderers disabled (audio/mimicry only).
    /// Mode B (Rare Visual Appearance): silhouette rendered during Corridor Watcher moments or active echo glimpses.
    /// </summary>
    public class CreatureAnimator : MonoBehaviour
    {
        [SerializeField] private Material voidMaterial;

        public bool IsVisuallyRevealed { get; private set; }
        public CreaturePose CurrentPose { get; private set; } = CreaturePose.Idle;

        private CreatureModelBuilder.RigRefs _rig;
        private bool _rigBuilt;
        private float _phase;
        private float _watchTwitchTimer;
        private float _headTiltTarget;

        public void Initialize(Material entityMat)
        {
            voidMaterial = entityMat;
            EnsureRig();
            SetVisualReveal(false);
        }

        private void Awake()
        {
            EnsureRig();
        }

        private void EnsureRig()
        {
            if (_rigBuilt) return;

            if (voidMaterial == null)
            {
                Shader s = Shader.Find("EchoMaze/EchoSurface") ?? Shader.Find("Universal Render Pipeline/Unlit");
                voidMaterial = new Material(s);
                voidMaterial.SetColor("_BaseColor", new Color(0.01f, 0.01f, 0.012f, 1f));
                voidMaterial.SetColor("_BandColor", new Color(0.004f, 0.005f, 0.006f, 1f));
                voidMaterial.SetColor("_EdgeColor", new Color(0.26f, 0.36f, 0.38f, 1f));
                voidMaterial.SetColor("_AmbientTint", Color.black);
                voidMaterial.SetColor("_TouchTint", new Color(0.08f, 0.11f, 0.12f, 1f));
                voidMaterial.SetFloat("_Smoothness", 0.14f);
                voidMaterial.SetFloat("_SurfaceMode", 3f);
            }

            _rig = CreatureModelBuilder.Build(transform, voidMaterial);
            _rigBuilt = true;
        }

        public void SetVisualReveal(bool visible)
        {
            EnsureRig();
            IsVisuallyRevealed = visible;
            if (_rig.Renderers == null) return;
            for (int i = 0; i < _rig.Renderers.Length; i++)
            {
                if (_rig.Renderers[i] != null)
                {
                    _rig.Renderers[i].enabled = visible;
                }
            }
        }

        public void TickAnimation(CreaturePose pose, float speed, float dt)
        {
            EnsureRig();
            CurrentPose = pose;
            if (dt <= 0f) return;

            float strideRate = pose == CreaturePose.Hunt
                ? Mathf.Clamp(speed * 1.45f, 4.5f, 7.5f)
                : (pose == CreaturePose.Walk ? Mathf.Clamp(speed * 1.2f, 1.8f, 3.6f) : 1.15f);

            _phase += dt * strideRate;
            _watchTwitchTimer -= dt;
            if (_watchTwitchTimer <= 0f)
            {
                _watchTwitchTimer = pose == CreaturePose.Watch ? 1.8f : 3.2f;
                _headTiltTarget = Mathf.Sin(_phase * 1.7f) * (pose == CreaturePose.Watch ? 22f : 12f);
            }

            float s = Mathf.Sin(_phase);
            float c = Mathf.Cos(_phase);

            switch (pose)
            {
                case CreaturePose.Watch:
                    // Uncanny motionless stare with slight slow head tilt
                    _rig.Hips.localPosition = new Vector3(0f, 1.24f + Mathf.Sin(_phase * 0.6f) * 0.012f, 0f);
                    _rig.Spine.localRotation = Quaternion.Euler(14f, 0f, 0f);
                    _rig.Head.localRotation = Quaternion.Slerp(_rig.Head.localRotation, Quaternion.Euler(-14f, 0f, _headTiltTarget), dt * 3f);
                    _rig.LeftShoulder.localRotation = Quaternion.Euler(4f, 0f, 6f);
                    _rig.RightShoulder.localRotation = Quaternion.Euler(6f, 0f, -6f);
                    _rig.LeftElbow.localRotation = Quaternion.Euler(-10f, 0f, 0f);
                    _rig.RightElbow.localRotation = Quaternion.Euler(-14f, 0f, 0f);
                    _rig.LeftHip.localRotation = Quaternion.identity;
                    _rig.RightHip.localRotation = Quaternion.identity;
                    _rig.LeftKnee.localRotation = Quaternion.identity;
                    _rig.RightKnee.localRotation = Quaternion.identity;
                    break;

                case CreaturePose.Hunt:
                    // Hunched forward lunge, clawing asymmetrical stride
                    _rig.Hips.localPosition = new Vector3(0f, 1.14f + Mathf.Abs(s) * 0.09f, 0f);
                    _rig.Spine.localRotation = Quaternion.Euler(34f, s * 6f, c * 4f);
                    _rig.Head.localRotation = Quaternion.Euler(-30f, -s * 5f, Mathf.Sin(_phase * 2.3f) * 8f);
                    _rig.LeftShoulder.localRotation = Quaternion.Euler(-52f + s * 28f, 0f, 12f);
                    _rig.RightShoulder.localRotation = Quaternion.Euler(-58f - s * 28f, 0f, -12f);
                    _rig.LeftElbow.localRotation = Quaternion.Euler(-28f - Mathf.Abs(c) * 14f, 0f, 0f);
                    _rig.RightElbow.localRotation = Quaternion.Euler(-24f - Mathf.Abs(s) * 14f, 0f, 0f);
                    _rig.LeftHip.localRotation = Quaternion.Euler(s * 34f, 0f, 0f);
                    _rig.RightHip.localRotation = Quaternion.Euler(-s * 34f, 0f, 0f);
                    _rig.LeftKnee.localRotation = Quaternion.Euler(Mathf.Max(0f, -s) * 32f, 0f, 0f);
                    _rig.RightKnee.localRotation = Quaternion.Euler(Mathf.Max(0f, s) * 32f, 0f, 0f);
                    break;

                case CreaturePose.Walk:
                    // Slow stalking glide, dragging elongated arms
                    _rig.Hips.localPosition = new Vector3(0f, 1.21f + Mathf.Abs(s) * 0.045f, 0f);
                    _rig.Spine.localRotation = Quaternion.Euler(18f, s * 4f, c * 2.5f);
                    _rig.Head.localRotation = Quaternion.Euler(-16f, -s * 3f, _headTiltTarget * 0.5f);
                    _rig.LeftShoulder.localRotation = Quaternion.Euler(-8f + s * 18f, 0f, 7f);
                    _rig.RightShoulder.localRotation = Quaternion.Euler(-4f - s * 18f, 0f, -7f);
                    _rig.LeftElbow.localRotation = Quaternion.Euler(-14f, 0f, 0f);
                    _rig.RightElbow.localRotation = Quaternion.Euler(-18f, 0f, 0f);
                    _rig.LeftHip.localRotation = Quaternion.Euler(s * 20f, 0f, 0f);
                    _rig.RightHip.localRotation = Quaternion.Euler(-s * 20f, 0f, 0f);
                    _rig.LeftKnee.localRotation = Quaternion.Euler(Mathf.Max(0f, -s) * 22f, 0f, 0f);
                    _rig.RightKnee.localRotation = Quaternion.Euler(Mathf.Max(0f, s) * 22f, 0f, 0f);
                    break;

                default:
                    // Eerie breathing idle
                    _rig.Hips.localPosition = new Vector3(0f, 1.23f + Mathf.Sin(_phase) * 0.018f, 0f);
                    _rig.Spine.localRotation = Quaternion.Euler(15f + Mathf.Sin(_phase) * 2.2f, 0f, 0f);
                    _rig.Head.localRotation = Quaternion.Slerp(_rig.Head.localRotation, Quaternion.Euler(-15f, 0f, _headTiltTarget), dt * 2f);
                    _rig.LeftShoulder.localRotation = Quaternion.Euler(2f, 0f, 5f + s * 1.5f);
                    _rig.RightShoulder.localRotation = Quaternion.Euler(4f, 0f, -5f - s * 1.5f);
                    _rig.LeftElbow.localRotation = Quaternion.Euler(-12f, 0f, 0f);
                    _rig.RightElbow.localRotation = Quaternion.Euler(-10f, 0f, 0f);
                    _rig.LeftHip.localRotation = Quaternion.identity;
                    _rig.RightHip.localRotation = Quaternion.identity;
                    _rig.LeftKnee.localRotation = Quaternion.identity;
                    _rig.RightKnee.localRotation = Quaternion.identity;
                    break;
            }
        }
    }
}
