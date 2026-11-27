using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Scotoma.Tests.EditMode
{
    public sealed class UnityCompatibilityEditModeTests
    {
        [Test]
        public void UnityCompatibility_UrpLitShaderValidatorIsAvailableThroughTypeCache()
        {
            var type = TypeCache.GetTypesDerivedFrom<ShaderGUI>()
                .Single(t => t.FullName == "UnityEditor.Rendering.Universal.ShaderGUI.LitShader");
            var validator = (ShaderGUI) System.Activator.CreateInstance(type, true);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Assert.IsNotNull(shader);
            var material = new Material(shader);
            try
            {
                Assert.DoesNotThrow(() => validator.ValidateMaterial(material));
            }
            finally
            {
                Object.DestroyImmediate(material);
            }
        }
    }
}
