using DIecast.Editor;
using UnityEditor;
using UnityEngine;

namespace DIecast.Samples.Shooting
{
    /// <summary>サンプルの Mold を、コードから作る。<see cref="MoldAuthoring"/> の使い方の例でもある。</summary>
    public static class ShootingSetup
    {
        [MenuItem("Tools/SPELs-DIecast Shooting sample/Create Molds")]
        public static void CreateMolds()
        {
            MoldAuthoring.Create("Samples/Bullet", typeof(BulletLifetime), root =>
            {
                root.AddComponent<Bullet>();
                AddSphere(root, 0.3f);
            });
            MoldAuthoring.Create("Samples/Cannon", typeof(CannonLifetime), root =>
            {
                Cannon cannon = root.AddComponent<Cannon>();
                AddSphere(root, 1f);
                GameObject popup = new("Result popup");
                popup.transform.SetParent(root.transform, false);
                TextMesh text = popup.AddComponent<TextMesh>();
                text.text = "Clear!";
                text.anchor = TextAnchor.MiddleCenter;
                text.characterSize = 0.5f;
                popup.SetActive(false);
                MoldAuthoring.SetReference(cannon, "popup", popup);
            });
            Debug.Log("[SPELs-DIecast] Created the Molds Samples/Bullet and Samples/Cannon.");
        }

        static void AddSphere(GameObject parent, float scale)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(parent.transform, false);
            sphere.transform.localScale = Vector3.one * scale;
        }
    }
}
