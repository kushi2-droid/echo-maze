using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EchoMaze
{
    /// <summary>
    /// Builds a low-poly, articulated void-black gaunt humanoid creature rig procedurally
    /// (elongated limbs, narrow ribcage, hunched neck, featureless head, splayed clawed hands).
    /// Used because Blender is not installed in this environment; lightweight for WebGL.
    /// </summary>
    public static class CreatureModelBuilder
    {
        public struct RigRefs
        {
            public Transform Root;
            public Transform Hips;
            public Transform Spine;
            public Transform Neck;
            public Transform Head;
            public Transform LeftShoulder;
            public Transform LeftElbow;
            public Transform RightShoulder;
            public Transform RightElbow;
            public Transform LeftHip;
            public Transform LeftKnee;
            public Transform RightHip;
            public Transform RightKnee;
            public Renderer[] Renderers;
        }

        public static RigRefs Build(Transform parent, Material voidMaterial)
        {
            var renderers = new List<Renderer>();
            var root = new GameObject("CreatureRig").transform;
            root.SetParent(parent, false);

            // Narrow high hips (elongated legs)
            var hips = CreateJoint("Hips", root, new Vector3(0f, 1.24f, 0f));
            AddMesh(hips, "Pelvis", BuildTaperedTube(0.11f, 0.08f, 0.24f, 7, 1.0f, 0.68f), new Vector3(0f, -0.05f, 0f), Vector3.zero, voidMaterial, renderers);

            // Hunched narrow torso / ribcage
            var spine = CreateJoint("Spine", hips, new Vector3(0f, 0.14f, 0.02f));
            spine.localRotation = Quaternion.Euler(14f, 0f, 0f);
            AddMesh(spine, "LowerSpine", BuildTaperedTube(0.065f, 0.105f, 0.42f, 7, 1.0f, 0.72f), new Vector3(0f, 0.20f, 0f), Vector3.zero, voidMaterial, renderers);
            AddMesh(spine, "Ribcage", BuildTaperedTube(0.11f, 0.18f, 0.44f, 8, 1.15f, 0.68f), new Vector3(0f, 0.56f, 0.02f), new Vector3(6f, 0f, 0f), voidMaterial, renderers);
            // Collar / protruding shoulder ridge
            AddMesh(spine, "Shoulders", BuildTaperedTube(0.24f, 0.18f, 0.13f, 7, 1.0f, 0.58f), new Vector3(0f, 0.78f, 0.02f), Vector3.zero, voidMaterial, renderers);

            // Long hunched neck & smooth featureless elongated head
            var neck = CreateJoint("Neck", spine, new Vector3(0f, 0.80f, 0.04f));
            neck.localRotation = Quaternion.Euler(22f, 0f, 0f);
            AddMesh(neck, "NeckMesh", BuildTaperedTube(0.062f, 0.048f, 0.24f, 6, 1.0f, 0.9f), new Vector3(0f, 0.11f, 0f), Vector3.zero, voidMaterial, renderers);

            var head = CreateJoint("Head", neck, new Vector3(0f, 0.22f, 0.02f));
            head.localRotation = Quaternion.Euler(-16f, 0f, 0f);
            AddMesh(head, "Cranium", BuildElongatedHead(), new Vector3(0f, 0.14f, 0.02f), Vector3.zero, voidMaterial, renderers);

            // Extremely long arms hanging past knees
            var leftShoulder = CreateJoint("LeftShoulder", spine, new Vector3(-0.24f, 0.75f, 0.02f));
            AddMesh(leftShoulder, "L_UpperArm", BuildTaperedTube(0.052f, 0.036f, 0.58f, 6, 1f, 1f), new Vector3(0f, -0.29f, 0f), Vector3.zero, voidMaterial, renderers);
            var leftElbow = CreateJoint("LeftElbow", leftShoulder, new Vector3(0f, -0.57f, 0f));
            AddMesh(leftElbow, "L_Forearm", BuildTaperedTube(0.038f, 0.026f, 0.66f, 6, 1f, 1f), new Vector3(0f, -0.33f, 0f), Vector3.zero, voidMaterial, renderers);
            AddClawedHand(leftElbow, new Vector3(0f, -0.66f, 0f), -1f, voidMaterial, renderers);

            var rightShoulder = CreateJoint("RightShoulder", spine, new Vector3(0.24f, 0.75f, 0.02f));
            AddMesh(rightShoulder, "R_UpperArm", BuildTaperedTube(0.052f, 0.036f, 0.58f, 6, 1f, 1f), new Vector3(0f, -0.29f, 0f), Vector3.zero, voidMaterial, renderers);
            var rightElbow = CreateJoint("RightElbow", rightShoulder, new Vector3(0f, -0.57f, 0f));
            AddMesh(rightElbow, "R_Forearm", BuildTaperedTube(0.038f, 0.026f, 0.66f, 6, 1f, 1f), new Vector3(0f, -0.33f, 0f), Vector3.zero, voidMaterial, renderers);
            AddClawedHand(rightElbow, new Vector3(0f, -0.66f, 0f), 1f, voidMaterial, renderers);

            // Long gaunt legs
            var leftHip = CreateJoint("LeftHip", hips, new Vector3(-0.11f, -0.06f, 0f));
            AddMesh(leftHip, "L_Thigh", BuildTaperedTube(0.068f, 0.044f, 0.62f, 6, 1f, 1f), new Vector3(0f, -0.31f, 0f), Vector3.zero, voidMaterial, renderers);
            var leftKnee = CreateJoint("LeftKnee", leftHip, new Vector3(0f, -0.62f, 0f));
            AddMesh(leftKnee, "L_Calf", BuildTaperedTube(0.045f, 0.028f, 0.62f, 6, 1f, 1f), new Vector3(0f, -0.31f, 0f), Vector3.zero, voidMaterial, renderers);
            AddMesh(leftKnee, "L_Foot", BuildTaperedTube(0.036f, 0.022f, 0.22f, 5, 1f, 0.6f), new Vector3(0f, -0.62f, 0.08f), new Vector3(90f, 0f, 0f), voidMaterial, renderers);

            var rightHip = CreateJoint("RightHip", hips, new Vector3(0.11f, -0.06f, 0f));
            AddMesh(rightHip, "R_Thigh", BuildTaperedTube(0.068f, 0.044f, 0.62f, 6, 1f, 1f), new Vector3(0f, -0.31f, 0f), Vector3.zero, voidMaterial, renderers);
            var rightKnee = CreateJoint("RightKnee", rightHip, new Vector3(0f, -0.62f, 0f));
            AddMesh(rightKnee, "R_Calf", BuildTaperedTube(0.045f, 0.028f, 0.62f, 6, 1f, 1f), new Vector3(0f, -0.31f, 0f), Vector3.zero, voidMaterial, renderers);
            AddMesh(rightKnee, "R_Foot", BuildTaperedTube(0.036f, 0.022f, 0.22f, 5, 1f, 0.6f), new Vector3(0f, -0.62f, 0.08f), new Vector3(90f, 0f, 0f), voidMaterial, renderers);

            return new RigRefs
            {
                Root = root,
                Hips = hips,
                Spine = spine,
                Neck = neck,
                Head = head,
                LeftShoulder = leftShoulder,
                LeftElbow = leftElbow,
                RightShoulder = rightShoulder,
                RightElbow = rightElbow,
                LeftHip = leftHip,
                LeftKnee = leftKnee,
                RightHip = rightHip,
                RightKnee = rightKnee,
                Renderers = renderers.ToArray()
            };
        }

        private static void AddClawedHand(Transform wristParent, Vector3 offset, float side, Material mat, List<Renderer> renderers)
        {
            var hand = CreateJoint(side < 0 ? "L_Hand" : "R_Hand", wristParent, offset);
            AddMesh(hand, "Palm", BuildTaperedTube(0.032f, 0.026f, 0.11f, 5, 1f, 0.55f), new Vector3(0f, -0.055f, 0f), Vector3.zero, mat, renderers);
            // Three elongated gaunt claws
            float[] spreads = { -16f, 0f, 16f };
            float[] lengths = { 0.20f, 0.25f, 0.19f };
            for (int i = 0; i < 3; i++)
            {
                AddMesh(
                    hand,
                    "Finger_" + i,
                    BuildTaperedTube(0.011f, 0.004f, lengths[i], 4, 1f, 1f),
                    new Vector3((i - 1) * 0.022f, -0.10f - lengths[i] * 0.45f, 0.01f),
                    new Vector3(14f, 0f, spreads[i] * side * -0.4f),
                    mat,
                    renderers);
            }
        }

        private static Transform CreateJoint(string name, Transform parent, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        private static void AddMesh(Transform parent, string name, Mesh mesh, Vector3 localPos, Vector3 localEuler, Material mat, List<Renderer> renderers)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = false;
            renderers.Add(mr);
        }

        private static Mesh BuildTaperedTube(float bottomRadius, float topRadius, float height, int sides, float scaleX, float scaleZ)
        {
            var mesh = new Mesh { name = "CreatureTube" };
            int vertCount = (sides + 1) * 2 + 2;
            var verts = new Vector3[vertCount];
            var tris = new List<int>(sides * 12);

            float halfH = height * 0.5f;
            for (int i = 0; i <= sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                float cx = Mathf.Cos(a);
                float sz = Mathf.Sin(a);
                verts[i] = new Vector3(cx * bottomRadius * scaleX, -halfH, sz * bottomRadius * scaleZ);
                verts[sides + 1 + i] = new Vector3(cx * topRadius * scaleX, halfH, sz * topRadius * scaleZ);
            }

            int bottomCenter = (sides + 1) * 2;
            int topCenter = bottomCenter + 1;
            verts[bottomCenter] = new Vector3(0f, -halfH, 0f);
            verts[topCenter] = new Vector3(0f, halfH, 0f);

            for (int i = 0; i < sides; i++)
            {
                int b0 = i;
                int b1 = i + 1;
                int t0 = sides + 1 + i;
                int t1 = sides + 1 + i + 1;

                tris.Add(b0); tris.Add(t0); tris.Add(b1);
                tris.Add(b1); tris.Add(t0); tris.Add(t1);
                tris.Add(bottomCenter); tris.Add(b0); tris.Add(b1);
                tris.Add(topCenter); tris.Add(t1); tris.Add(t0);
            }

            mesh.vertices = verts;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildElongatedHead()
        {
            // Minimalist deformed oval skull (low-poly sphere warped tall/narrow with tapered chin)
            const int rings = 6;
            const int segs = 8;
            var verts = new List<Vector3>();
            var tris = new List<int>();

            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                float phi = v * Mathf.PI;
                float y = Mathf.Cos(phi);
                float rad = Mathf.Sin(phi);
                float jawTaper = y < 0f ? Mathf.Lerp(1.0f, 0.58f, -y) : 1.0f;

                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float theta = u * Mathf.PI * 2f;
                    float x = Mathf.Cos(theta) * rad * 0.115f * jawTaper;
                    float z = Mathf.Sin(theta) * rad * 0.145f * jawTaper;
                    verts.Add(new Vector3(x, y * 0.19f, z));
                }
            }

            int stride = segs + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int a = r * stride + s;
                    int b = a + 1;
                    int c = (r + 1) * stride + s;
                    int d = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            }

            var mesh = new Mesh { name = "CreatureHead" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
