using UnityEngine;

namespace NH44
{
    /// <summary>
    /// Builds a smooth, rounded articulated humanoid character rig (capsules &amp; spheres,
    /// zero blocky cube limbs) and animates idle breathing, walk/jog/sprint stride, and crouch.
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

            var topMat = Palette.MakeLitMaterial($"M_Top_{name}", topColor, 0.20f);
            var pantsMat = Palette.MakeLitMaterial($"M_Pants_{name}", pantsColor, 0.14f);
            var skinMat = Palette.MakeLitMaterial($"M_Skin_{name}", skinColor, 0.26f);
            var hairMat = Palette.MakeLitMaterial($"M_Hair_{name}", hairColor, 0.22f);
            var shoeMat = Palette.MakeLitMaterial($"M_Shoe_{name}", new Color(0.14f, 0.13f, 0.12f), 0.28f);

            var bodyPivot = new GameObject("BodyPivot").transform;
            bodyPivot.SetParent(root, false);

            // Smooth pelvis
            AddShape(bodyPivot, PrimitiveType.Capsule, "Hips", new Vector3(0f, 0.89f, 0f), new Vector3(0.31f, 0.15f, 0.22f), Quaternion.Euler(0f, 0f, 90f), pantsMat);

            // Rounded legs pivoted at hip (0.86m) so feet touch ground cleanly
            var leftLeg = MakeLimbPivot(bodyPivot, "LeftLegPivot", new Vector3(-0.095f, 0.86f, 0f));
            AddShape(leftLeg, PrimitiveType.Capsule, "LeftLeg", new Vector3(0f, -0.40f, 0f), new Vector3(0.135f, 0.42f, 0.14f), Quaternion.identity, pantsMat);
            AddShape(leftLeg, PrimitiveType.Capsule, "LeftShoe", new Vector3(0f, -0.80f, 0.055f), new Vector3(0.125f, 0.14f, 0.105f), Quaternion.Euler(90f, 0f, 0f), shoeMat);

            var rightLeg = MakeLimbPivot(bodyPivot, "RightLegPivot", new Vector3(0.095f, 0.86f, 0f));
            AddShape(rightLeg, PrimitiveType.Capsule, "RightLeg", new Vector3(0f, -0.40f, 0f), new Vector3(0.135f, 0.42f, 0.14f), Quaternion.identity, pantsMat);
            AddShape(rightLeg, PrimitiveType.Capsule, "RightShoe", new Vector3(0f, -0.80f, 0.055f), new Vector3(0.125f, 0.14f, 0.105f), Quaternion.Euler(90f, 0f, 0f), shoeMat);

            // Rounded torso & shoulders
            AddShape(bodyPivot, PrimitiveType.Capsule, "Torso", new Vector3(0f, 1.24f, 0f), new Vector3(0.37f, 0.34f, 0.24f), Quaternion.identity, topMat);
            AddShape(bodyPivot, PrimitiveType.Capsule, "Shoulders", new Vector3(0f, 1.44f, 0f), new Vector3(0.18f, 0.25f, 0.20f), Quaternion.Euler(0f, 0f, 90f), topMat);

            // Rounded hero backpack with subtle reflective strap
            if (isHero)
            {
                var packMat = Palette.MakeLitMaterial("M_HeroPack", new Color(0.20f, 0.23f, 0.26f), 0.22f);
                AddShape(bodyPivot, PrimitiveType.Capsule, "Backpack", new Vector3(0f, 1.24f, -0.165f), new Vector3(0.27f, 0.24f, 0.15f), Quaternion.identity, packMat);
                AddShape(bodyPivot, PrimitiveType.Capsule, "PackAccent", new Vector3(0f, 1.33f, -0.235f), new Vector3(0.045f, 0.10f, 0.03f), Quaternion.Euler(0f, 0f, 90f),
                    Palette.MakeLitMaterial("M_PackAccent", Palette.AccentOchre, 0.4f));
            }

            // Rounded arms & hands
            var leftArm = MakeLimbPivot(bodyPivot, "LeftArmPivot", new Vector3(-0.245f, 1.45f, 0f));
            AddShape(leftArm, PrimitiveType.Capsule, "LeftSleeve", new Vector3(0f, -0.18f, 0f), new Vector3(0.11f, 0.20f, 0.11f), Quaternion.identity, topMat);
            AddShape(leftArm, PrimitiveType.Capsule, "LeftForearm", new Vector3(0f, -0.40f, 0f), new Vector3(0.09f, 0.16f, 0.09f), Quaternion.identity, skinMat);
            AddShape(leftArm, PrimitiveType.Sphere, "LeftHand", new Vector3(0f, -0.55f, 0f), new Vector3(0.085f, 0.095f, 0.08f), Quaternion.identity, skinMat);

            var rightArm = MakeLimbPivot(bodyPivot, "RightArmPivot", new Vector3(0.245f, 1.45f, 0f));
            AddShape(rightArm, PrimitiveType.Capsule, "RightSleeve", new Vector3(0f, -0.18f, 0f), new Vector3(0.11f, 0.20f, 0.11f), Quaternion.identity, topMat);
            AddShape(rightArm, PrimitiveType.Capsule, "RightForearm", new Vector3(0f, -0.40f, 0f), new Vector3(0.09f, 0.16f, 0.09f), Quaternion.identity, skinMat);
            AddShape(rightArm, PrimitiveType.Sphere, "RightHand", new Vector3(0f, -0.55f, 0f), new Vector3(0.085f, 0.095f, 0.08f), Quaternion.identity, skinMat);

            // Neck, rounded head & styled hair volume
            AddShape(bodyPivot, PrimitiveType.Cylinder, "Neck", new Vector3(0f, 1.56f, 0f), new Vector3(0.105f, 0.055f, 0.105f), Quaternion.identity, skinMat);
            var head = MakeLimbPivot(bodyPivot, "HeadPivot", new Vector3(0f, 1.62f, 0f));
            AddShape(head, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.10f, 0f), new Vector3(0.22f, 0.255f, 0.23f), Quaternion.identity, skinMat);
            AddShape(head, PrimitiveType.Sphere, "HairCrown", new Vector3(0f, 0.155f, -0.015f), new Vector3(0.238f, 0.175f, 0.238f), Quaternion.identity, hairMat);
            AddShape(head, PrimitiveType.Sphere, "HairBack", new Vector3(0f, 0.10f, -0.055f), new Vector3(0.21f, 0.16f, 0.18f), Quaternion.identity, hairMat);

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
                ? Mathf.Abs(Mathf.Sin(_phase)) * 0.055f * speedNorm
                : Mathf.Sin(_phase) * 0.010f;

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
            _leftArm.localRotation = Quaternion.Euler(armSwing, 0f, -5f);
            _rightArm.localRotation = Quaternion.Euler(-armSwing, 0f, 5f);
            _head.localRotation = Quaternion.Euler(-forwardLean * 0.5f, 0f, 0f);
        }

        private static Transform MakeLimbPivot(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name).transform;
            go.SetParent(parent, false);
            go.localPosition = localPos;
            return go;
        }

        private static void AddShape(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 scale, Quaternion localRot, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;
            Object.Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
