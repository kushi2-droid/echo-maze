using System.Collections.Generic;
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
    /// Animation and visibility-mode controller for the sculpted Blender EchoCreature.fbx
    /// (weighted Armature), with automatic fallback to procedural rig for isolated unit tests.
    /// Mode A (Invisible Presence): renderers disabled (audio/mimicry only).
    /// Mode B (Rare Visual Appearance): silhouette rendered during Corridor Watcher moments or active echo glimpses.
    /// </summary>
    public class CreatureAnimator : MonoBehaviour
    {
        [SerializeField] private Material voidMaterial;
        [SerializeField] private GameObject fbxPrefab;

        public bool IsVisuallyRevealed { get; private set; }
        public bool UsingBlenderModel { get; private set; }
        public CreaturePose CurrentPose { get; private set; } = CreaturePose.Idle;

        private CreatureModelBuilder.RigRefs _rig;
        private Renderer[] _allRenderers;
        private Quaternion[] _baseLocalRot;
        private Vector3 _hipsBasePos;
        private Transform[] _boneList;
        private bool _rigBuilt;
        private float _phase;
        private float _watchTwitchTimer;
        private float _headTiltTarget;

        public void Initialize(Material entityMat, GameObject creatureFbx = null)
        {
            voidMaterial = entityMat;
            if (creatureFbx != null)
            {
                fbxPrefab = creatureFbx;
            }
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
                voidMaterial.SetColor("_BaseColor", new Color(0.008f, 0.008f, 0.010f, 1f));
                voidMaterial.SetColor("_BandColor", new Color(0.003f, 0.003f, 0.004f, 1f));
                voidMaterial.SetColor("_EdgeColor", new Color(0.22f, 0.30f, 0.32f, 1f));
                voidMaterial.SetColor("_AmbientTint", Color.black);
                voidMaterial.SetColor("_TouchTint", new Color(0.06f, 0.08f, 0.09f, 1f));
                voidMaterial.SetFloat("_Smoothness", 0.12f);
                voidMaterial.SetFloat("_SurfaceMode", 3f);
            }

            if (fbxPrefab != null)
            {
                GameObject instance = Instantiate(fbxPrefab, transform);
                instance.name = "EchoCreature_Blender";
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;

                var renderers = instance.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    renderers[i].sharedMaterial = voidMaterial;
                    renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    renderers[i].receiveShadows = false;
                }
                _allRenderers = renderers;

                _rig = new CreatureModelBuilder.RigRefs
                {
                    Root = instance.transform,
                    Hips = FindBone(instance.transform, "Hips"),
                    Spine = FindBone(instance.transform, "Spine"),
                    Neck = FindBone(instance.transform, "Neck"),
                    Head = FindBone(instance.transform, "Head"),
                    LeftShoulder = FindBone(instance.transform, "LeftUpperArm"),
                    LeftElbow = FindBone(instance.transform, "LeftForearm"),
                    RightShoulder = FindBone(instance.transform, "RightUpperArm"),
                    RightElbow = FindBone(instance.transform, "RightForearm"),
                    LeftHip = FindBone(instance.transform, "LeftThigh"),
                    LeftKnee = FindBone(instance.transform, "LeftShin"),
                    RightHip = FindBone(instance.transform, "RightThigh"),
                    RightKnee = FindBone(instance.transform, "RightShin"),
                    Renderers = renderers
                };
                UsingBlenderModel = true;
            }
            else
            {
                _rig = CreatureModelBuilder.Build(transform, voidMaterial);
                _allRenderers = _rig.Renderers;
                UsingBlenderModel = false;
            }

            // Capture rest-pose rotations so both Blender FBX bones and procedural rigs animate cleanly
            _boneList = new[]
            {
                _rig.Spine, _rig.Neck, _rig.Head,
                _rig.LeftShoulder, _rig.LeftElbow,
                _rig.RightShoulder, _rig.RightElbow,
                _rig.LeftHip, _rig.LeftKnee,
                _rig.RightHip, _rig.RightKnee
            };
            _baseLocalRot = new Quaternion[_boneList.Length];
            for (int i = 0; i < _boneList.Length; i++)
            {
                _baseLocalRot[i] = _boneList[i] != null ? _boneList[i].localRotation : Quaternion.identity;
            }
            _hipsBasePos = _rig.Hips != null ? _rig.Hips.localPosition : new Vector3(0f, 1.24f, 0f);
            _rigBuilt = true;
        }

        private static Transform FindBone(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t;
            }
            return null;
        }

        private void ApplyBoneOffset(int idx, Vector3 eulerOffset)
        {
            Transform b = _boneList[idx];
            if (b != null)
            {
                b.localRotation = _baseLocalRot[idx] * Quaternion.Euler(eulerOffset);
            }
        }

        public void SetVisualReveal(bool visible)
        {
            EnsureRig();
            IsVisuallyRevealed = visible;
            if (_allRenderers == null) return;
            for (int i = 0; i < _allRenderers.Length; i++)
            {
                if (_allRenderers[i] != null)
                {
                    _allRenderers[i].enabled = visible;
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
                _headTiltTarget = Mathf.Sin(_phase * 1.7f) * (pose == CreaturePose.Watch ? 20f : 11f);
            }

            float s = Mathf.Sin(_phase);
            float c = Mathf.Cos(_phase);

            // Indices: 0=Spine, 1=Neck, 2=Head, 3=LUpper, 4=LFore, 5=RUpper, 6=RFore, 7=LHip, 8=LKnee, 9=RHip, 10=RKnee
            switch (pose)
            {
                case CreaturePose.Watch:
                    if (_rig.Hips != null) _rig.Hips.localPosition = _hipsBasePos + new Vector3(0f, Mathf.Sin(_phase * 0.6f) * 0.012f, 0f);
                    ApplyBoneOffset(0, new Vector3(6f, 0f, 0f));
                    ApplyBoneOffset(1, new Vector3(4f, 0f, 0f));
                    ApplyBoneOffset(2, new Vector3(-6f, 0f, _headTiltTarget));
                    ApplyBoneOffset(3, new Vector3(4f, 0f, 4f));
                    ApplyBoneOffset(4, new Vector3(-8f, 0f, 0f));
                    ApplyBoneOffset(5, new Vector3(4f, 0f, -4f));
                    ApplyBoneOffset(6, new Vector3(-10f, 0f, 0f));
                    ApplyBoneOffset(7, Vector3.zero);
                    ApplyBoneOffset(8, Vector3.zero);
                    ApplyBoneOffset(9, Vector3.zero);
                    ApplyBoneOffset(10, Vector3.zero);
                    break;

                case CreaturePose.Hunt:
                    if (_rig.Hips != null) _rig.Hips.localPosition = _hipsBasePos + new Vector3(0f, -0.08f + Mathf.Abs(s) * 0.085f, 0f);
                    ApplyBoneOffset(0, new Vector3(24f, s * 6f, c * 4f));
                    ApplyBoneOffset(1, new Vector3(-8f, 0f, 0f));
                    ApplyBoneOffset(2, new Vector3(-18f, -s * 5f, Mathf.Sin(_phase * 2.3f) * 7f));
                    ApplyBoneOffset(3, new Vector3(-42f + s * 26f, 0f, 10f));
                    ApplyBoneOffset(4, new Vector3(-24f - Mathf.Abs(c) * 14f, 0f, 0f));
                    ApplyBoneOffset(5, new Vector3(-48f - s * 26f, 0f, -10f));
                    ApplyBoneOffset(6, new Vector3(-22f - Mathf.Abs(s) * 14f, 0f, 0f));
                    ApplyBoneOffset(7, new Vector3(s * 32f, 0f, 0f));
                    ApplyBoneOffset(8, new Vector3(Mathf.Max(0f, -s) * 32f, 0f, 0f));
                    ApplyBoneOffset(9, new Vector3(-s * 32f, 0f, 0f));
                    ApplyBoneOffset(10, new Vector3(Mathf.Max(0f, s) * 32f, 0f, 0f));
                    break;

                case CreaturePose.Walk:
                    if (_rig.Hips != null) _rig.Hips.localPosition = _hipsBasePos + new Vector3(0f, Mathf.Abs(s) * 0.042f, 0f);
                    ApplyBoneOffset(0, new Vector3(10f, s * 4f, c * 2.5f));
                    ApplyBoneOffset(1, new Vector3(-3f, 0f, 0f));
                    ApplyBoneOffset(2, new Vector3(-8f, -s * 3f, _headTiltTarget * 0.5f));
                    ApplyBoneOffset(3, new Vector3(-6f + s * 18f, 0f, 6f));
                    ApplyBoneOffset(4, new Vector3(-12f, 0f, 0f));
                    ApplyBoneOffset(5, new Vector3(-4f - s * 18f, 0f, -6f));
                    ApplyBoneOffset(6, new Vector3(-14f, 0f, 0f));
                    ApplyBoneOffset(7, new Vector3(s * 20f, 0f, 0f));
                    ApplyBoneOffset(8, new Vector3(Mathf.Max(0f, -s) * 22f, 0f, 0f));
                    ApplyBoneOffset(9, new Vector3(-s * 20f, 0f, 0f));
                    ApplyBoneOffset(10, new Vector3(Mathf.Max(0f, s) * 22f, 0f, 0f));
                    break;

                default:
                    if (_rig.Hips != null) _rig.Hips.localPosition = _hipsBasePos + new Vector3(0f, Mathf.Sin(_phase) * 0.018f, 0f);
                    ApplyBoneOffset(0, new Vector3(5f + Mathf.Sin(_phase) * 2f, 0f, 0f));
                    ApplyBoneOffset(1, Vector3.zero);
                    ApplyBoneOffset(2, new Vector3(-5f, 0f, _headTiltTarget));
                    ApplyBoneOffset(3, new Vector3(2f, 0f, 4f + s * 1.5f));
                    ApplyBoneOffset(4, new Vector3(-10f, 0f, 0f));
                    ApplyBoneOffset(5, new Vector3(3f, 0f, -4f - s * 1.5f));
                    ApplyBoneOffset(6, new Vector3(-9f, 0f, 0f));
                    ApplyBoneOffset(7, Vector3.zero);
                    ApplyBoneOffset(8, Vector3.zero);
                    ApplyBoneOffset(9, Vector3.zero);
                    ApplyBoneOffset(10, Vector3.zero);
                    break;
            }
        }
    }
}
