using UnityEngine;

namespace NH44
{
    /// <summary>
    /// Builds a grounded, articulated humanoid character rig (head, hair, torso,
    /// shoulders/arms, legs, shoes, optional backpack) and animates idle breathing,
    /// walk/jog/sprint stride, and crouch pose without external animation clips.
    /// </summary>
    public sealed class CityActorRig
    {
        public readonly Transform Root;
        private readonly Transform _bodyPivot;
        private readonly Transform _leftLeg;
        private readonly Transform _rightLeg;
        private readonly Transform _leftArm;
        private readonly Transform _rightArm;
        private readonly Transform _head;
        private float _phase;
        private readonly float _baseBodyY;

        private CityActorRig(
            Transform root,
            Transform bodyPivot,
            Transform leftLeg,
            Transform rightLeg,
            Transform leftArm,
            Transform rightArm,
            Transform head,
            float baseBodyY)
        {
            Root = root;
            _bodyPivot = bodyPivot;
            _leftLeg = leftLeg;
            _rightLeg = rightLeg;
            _leftArm = leftArm;
            _rightArm = rightArm;
            _head = head;
            _baseBodyY = baseBodyY;
        }

        public static CityActorRig Build(
            Transform parent,
            string name,
            Color topColor,
            Color pantsColor,
            Color skinColor,
            Color hairColor,
            bool isHero)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);

            var topMat = Palette.MakeLitMaterial($"M_Top_{name}", topColor, 0.22f);
            var pantsMat = Palette.MakeLitMaterial($"M_Pants_{name}", pantsColor, 0.16f);
            var skinMat = Palette.MakeLitMaterial($"M_Skin_{name}", skinColor, 0.28f);
            var hairMat = Palette.MakeLitMaterial($"M_Hair_{name}", hairColor, 0.18f);
            var shoeMat = Palette.MakeLitMaterial($"M_Shoe_{name}", new Color(0.14f, 0.13f, 0.12f), 0.25f);

            var bodyPivot = new GameObject("BodyPivot").transform;
            bodyPivot.SetParent(root, false);
            bodyPivot.localPosition = Vector3.zero;

            // Pelvis / hips
            AddPart(bodyPivot, "Hips", new Vector3(0f, 0.90f, 0f), new Vector3(0.32f, 0.16f, 0.22f), pantsMat);

            // Legs (pivoted at hip height 0.86m so feet rest cleanly at y = 0)
            var leftLeg = MakeLimbPivot(bodyPivot, "LeftLegPivot", new Vector3(-0.095f, 0.86f, 0f));
            AddPart(leftLeg, "LeftLeg", new Vector3(0f, -0.39f, 0f), new Vector3(0.13f, 0.74f, 0.14f), pantsMat);
            AddPart(leftLeg, "LeftShoe", new Vector3(0f, -0.80f, 0.055f), new Vector3(0.125f, 0.10f, 0.24f), shoeMat);

            var rightLeg = MakeLimbPivot(bodyPivot, "RightLegPivot", new Vector3(0.095f, 0.86f, 0f));
            AddPart(rightLeg, "RightLeg", new Vector3(0f, -0.39f, 0f), new Vector3(0.13f, 0.74f, 0.14f), pantsMat);
            AddPart(rightLeg, "RightShoe", new Vector3(0f, -0.80f, 0.055f), new Vector3(0.125f, 0.10f, 0.24f), shoeMat);

            // Torso / jacket
            AddPart(bodyPivot, "Torso", new Vector3(0f, 1.24f, 0f), new Vector3(0.38f, 0.56f, 0.23f), topMat);

            // Optional hero backpack for iconic third-person silhouette
            if (isHero)
            {
                var packMat = Palette.MakeLitMaterial("M_HeroPack", new Color(0.22f, 0.25f, 0.28f), 0.2f);
                AddPart(bodyPivot, "Backpack", new Vector3(0f, 1.26f, -0.17f), new Vector3(0.28f, 0.38f, 0.14f), packMat);
                AddPart(bodyPivot, "PackAccent", new Vector3(0f, 1.38f, -0.245f), new Vector3(0.18f, 0.05f, 0.02f),
                    Palette.MakeLitMaterial("M_PackAccent", Palette.AccentOchre, 0.35f));
            }

            // Arms (pivoted at shoulder 1.46m)
            var leftArm = MakeLimbPivot(bodyPivot, "LeftArmPivot", new Vector3(-0.245f, 1.46f, 0f));
            AddPart(leftArm, "LeftSleeve", new Vector3(0f, -0.18f, 0f), new Vector3(0.11f, 0.36f, 0.11f), topMat);
            AddPart(leftArm, "LeftHand", new Vector3(0f, -0.44f, 0f), new Vector3(0.085f, 0.20f, 0.085f), skinMat);

            var rightArm = MakeLimbPivot(bodyPivot, "RightArmPivot", new Vector3(0.245f, 1.46f, 0f));
            AddPart(rightArm, "RightSleeve", new Vector3(0f, -0.18f, 0f), new Vector3(0.11f, 0.36f, 0.11f), topMat);
            AddPart(rightArm, "RightHand", new Vector3(0f, -0.44f, 0f), new Vector3(0.085f, 0.20f, 0.085f), skinMat);

            // Neck & Head
            AddPart(bodyPivot, "Neck", new Vector3(0f, 1.56f, 0f), new Vector3(0.11f, 0.08f, 0.11f), skinMat);
            var head = MakeLimbPivot(bodyPivot, "HeadPivot", new Vector3(0f, 1.62f, 0f));
            var skull = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            skull.name = "Head";
            skull.transform.SetParent(head, false);
            skull.transform.localPosition = new Vector3(0f, 0.10f, 0f);
            skull.transform.localScale = new Vector3(0.23f, 0.25f, 0.24f);
            Object.Destroy(skull.GetComponent<Collider>());
            skull.GetComponent<Renderer>().sharedMaterial = skinMat;

            // Hair cap
            var hair = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            hair.name = "Hair";
            hair.transform.SetParent(head, false);
            hair.transform.localPosition = new Vector3(0f, 0.15f, -0.02f);
            hair.transform.localScale = new Vector3(0.245f, 0.17f, 0.245f);
            Object.Destroy(hair.GetComponent<Collider>());
            hair.GetComponent<Renderer>().sharedMaterial = hairMat;

            return new CityActorRig(root, bodyPivot, leftLeg, rightLeg, leftArm, rightArm, head, 0f);
        }

        public void Animate(float planarSpeed, bool crouching, float dt)
        {
            float speedNorm = Mathf.Clamp01(planarSpeed / 6.5f);
            float freq = Mathf.Lerp(1.8f, 11.5f, speedNorm);
            _phase += dt * freq;

            float swing = Mathf.Sin(_phase) * Mathf.Lerp(0f, 38f, speedNorm);
            float armSwing = -swing * 0.85f;
            float bob = speedNorm > 0.05f
                ? Mathf.Abs(Mathf.Sin(_phase)) * 0.06f * speedNorm
                : Mathf.Sin(_phase) * 0.012f;

            float crouchDrop = crouching ? -0.32f : 0f;
            _bodyPivot.localPosition = Vector3.Lerp(
                _bodyPivot.localPosition,
                new Vector3(0f, _baseBodyY + crouchDrop + bob, 0f),
                Mathf.Clamp01(dt * 12f));

            float forwardLean = crouching ? 14f : speedNorm * 6f;
            _bodyPivot.localRotation = Quaternion.Lerp(
                _bodyPivot.localRotation,
                Quaternion.Euler(forwardLean, 0f, 0f),
                Mathf.Clamp01(dt * 10f));

            _leftLeg.localRotation = Quaternion.Euler(crouching ? -28f + swing * 0.4f : swing, 0f, 0f);
            _rightLeg.localRotation = Quaternion.Euler(crouching ? -28f - swing * 0.4f : -swing, 0f, 0f);
            _leftArm.localRotation = Quaternion.Euler(armSwing, 0f, -4f);
            _rightArm.localRotation = Quaternion.Euler(-armSwing, 0f, 4f);
            _head.localRotation = Quaternion.Euler(-forwardLean * 0.5f, 0f, 0f);
        }

        private static Transform MakeLimbPivot(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name).transform;
            go.SetParent(parent, false);
            go.localPosition = localPos;
            return go;
        }

        private static void AddPart(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Object.Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
