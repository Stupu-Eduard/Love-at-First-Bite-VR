using NUnit.Framework;
using UnityEngine;

public class CookableSearShaderTests
{
    const string ShaderName = "LoveAtFirstBite/CookableSear";

    [Test]
    public void TheShader_ExistsAndIsSupported()
    {
        var shader = Shader.Find(ShaderName);

        Assert.IsNotNull(shader, "Shader '" + ShaderName + "' was not found. Check Assets/Shaders/CookableSear.shader for compile errors.");
        Assert.IsTrue(shader.isSupported);
    }

    [TestCase("_BaseMap")]
    [TestCase("_BaseColor")]
    [TestCase("_Smoothness")]
    [TestCase("_Metallic")]
    [TestCase("_CookRamp")]
    [TestCase("_RawColor")]
    [TestCase("_AlmostDoneColor")]
    [TestCase("_CookedColor")]
    [TestCase("_BurnedColor")]
    [TestCase("_AlmostDoneAt")]
    [TestCase("_CookedAt")]
    [TestCase("_SearDown")]
    [TestCase("_SearUp")]
    [TestCase("_SearAxis")]
    public void TheShader_HasTheProperty(string property)
    {
        var shader = Shader.Find(ShaderName);
        Assert.IsNotNull(shader);

        Assert.GreaterOrEqual(shader.FindPropertyIndex(property), 0, "Missing property " + property);
    }

    // Cookable writes _SearDown and _SearUp with these exact names. If the shader is renamed, the sear would silently stop working.
    [Test]
    public void ThePropertyNamesThatCookableSends_AreInTheShader()
    {
        var shader = Shader.Find(ShaderName);
        Assert.IsNotNull(shader);

        Assert.GreaterOrEqual(shader.FindPropertyIndex("_SearDown"), 0);
        Assert.GreaterOrEqual(shader.FindPropertyIndex("_SearUp"), 0);
    }

    [Test]
    public void AMaterial_KeepsTheBaseColorWhenTheShaderIsSwitched()
    {
        // The state materials are switched to this shader in place, so the color must survive.
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var sear = Shader.Find(ShaderName);
        Assert.IsNotNull(sear);
        if (lit == null) Assert.Ignore("URP Lit shader not available in this test run.");

        var material = new Material(lit);
        try
        {
            material.SetColor("_BaseColor", new Color(0.34f, 0.13f, 0.055f));
            material.shader = sear;

            var color = material.GetColor("_BaseColor");
            Assert.AreEqual(0.34f, color.r, 0.001f);
            Assert.AreEqual(0.13f, color.g, 0.001f);
            Assert.AreEqual(0.055f, color.b, 0.001f);
        }
        finally { Object.DestroyImmediate(material); }
    }
}
