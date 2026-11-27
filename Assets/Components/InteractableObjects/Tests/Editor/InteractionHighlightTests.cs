using Interaction;
using NUnit.Framework;
using UnityEngine;

public class InteractionHighlightTests
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private const float Tolerance = 0.001f;

    [Test]
    public void Brighten_ScalesRgb_KeepsAlpha()
    {
        Color result = InteractionHighlight.Brighten(new Color(0.2f, 0.4f, 0.6f, 0.5f), 1.5f);

        AssertColor(new Color(0.3f, 0.6f, 0.9f, 0.5f), result);
    }

    [Test]
    public void Brighten_FactorOne_Unchanged()
    {
        Color color = new Color(0.1f, 0.7f, 0.3f, 0.8f);

        AssertColor(color, InteractionHighlight.Brighten(color, 1f));
    }

    [Test]
    public void Apply_SkipsRenderersWithOwnPropertyBlock()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Assume.That(shader, Is.Not.Null, "URP Lit shader not found");

        Color baseColor = new Color(0.4f, 0.3f, 0.2f, 1f);
        Material material = new Material(shader);
        material.SetColor(BaseColorId, baseColor);

        GameObject root = new GameObject("InteractionHighlightTest");
        try
        {
            Interactable interactable = root.AddComponent<Interactable>();
            Renderer plain = CreateCube(root.transform, material);
            Renderer owned = CreateCube(root.transform, material);

            MaterialPropertyBlock ownBlock = new MaterialPropertyBlock();
            ownBlock.SetColor(BaseColorId, Color.red);
            owned.SetPropertyBlock(ownBlock);

            InteractionHighlight highlight = new InteractionHighlight { Brightness = 1.5f };

            highlight.Apply(interactable, true);

            Assert.AreSame(interactable, highlight.Target);
            Assert.IsTrue(plain.HasPropertyBlock());
            AssertColor(InteractionHighlight.Brighten(baseColor, 1.5f), GetBlockColor(plain));
            AssertColor(Color.red, GetBlockColor(owned));

            highlight.Apply(interactable, false);

            Assert.IsNull(highlight.Target);
            Assert.IsFalse(plain.HasPropertyBlock());
            Assert.IsTrue(owned.HasPropertyBlock());
            AssertColor(Color.red, GetBlockColor(owned));
        }
        finally
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(material);
        }
    }

    private static Renderer CreateCube(Transform parent, Material material)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.transform.SetParent(parent, false);
        Renderer renderer = cube.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        return renderer;
    }

    private static Color GetBlockColor(Renderer renderer)
    {
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);
        return block.GetColor(BaseColorId);
    }

    private static void AssertColor(Color expected, Color actual)
    {
        Assert.AreEqual(expected.r, actual.r, Tolerance, "r");
        Assert.AreEqual(expected.g, actual.g, Tolerance, "g");
        Assert.AreEqual(expected.b, actual.b, Tolerance, "b");
        Assert.AreEqual(expected.a, actual.a, Tolerance, "a");
    }
}
