using System.Linq;
using NUnit.Framework;
using UnityEditor.Compilation;

namespace Moozensoft.Oblique.Tests.EditMode
{
    public class PackageAssemblyTests
    {
        [Test]
        public void PlayerIncludesRuntimeButExcludesEditorAndTests()
        {
            var playerAssemblies = CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies)
                .Select(assembly => assembly.name)
                .Where(name => name.StartsWith("Moozensoft.Oblique"));

            Assert.That(playerAssemblies, Is.EquivalentTo(new[] { "Moozensoft.Oblique" }));
        }

        [Test]
        public void EditorReferencesRuntimeAndTilemapTools()
        {
            var editor = CompilationPipeline.GetAssemblies(AssembliesType.Editor)
                .Single(assembly => assembly.name == "Moozensoft.Oblique.Editor");
            var references = editor.assemblyReferences.Select(assembly => assembly.name);

            Assert.That(references, Does.Contain("Moozensoft.Oblique"));
            Assert.That(references, Does.Contain("Unity.2D.Tilemap.Editor"));
        }
    }
}
