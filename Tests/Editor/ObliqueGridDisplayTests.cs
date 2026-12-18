using System.Linq;
using Moozensoft.Oblique.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Moozensoft.Oblique.Tests.EditMode
{
    public class ObliqueGridDisplayTests
    {
        [Test]
        public void GridAndChildSelectionUseTheirOwnTransformsAndRespectLayout()
        {
            var root = new GameObject("Grid", typeof(Grid), typeof(ObliqueGrid));
            try
            {
                var grid = root.GetComponent<Grid>();
                var layout = root.GetComponent<ObliqueGrid>();
                layout.TrySetSkew(new Vector2(.25f, 0));
                var child = new GameObject("Layer");
                child.transform.SetParent(root.transform, false);
                child.AddComponent<Tilemap>();
                child.transform.localPosition = Vector3.right;
                Assert.AreSame(root.transform, ObliqueGridDisplay.Target(root, out var owner));
                Assert.AreSame(layout, owner);
                Assert.AreSame(child.transform, ObliqueGridDisplay.Target(child, out owner));
                Assert.AreSame(layout, owner);
                layout.enabled = false;
                Assert.IsNull(ObliqueGridDisplay.Target(child, out _));
                layout.enabled = true;
                grid.cellLayout = GridLayout.CellLayout.Isometric;
                Assert.IsNull(ObliqueGridDisplay.Target(root, out _));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void PaletteCoversEmptyViewportWithProjectedRowsAndColumns()
        {
            ObliqueProjection.TryCreate(new Vector2(1, .5f), new Vector2(.25f, 0), out var projection);
            var rect = new Rect(0, 0, 320, 192);
            var range = ObliqueGridDisplay.PaletteBounds(rect, rect.center, 64, projection);
            Assert.AreEqual(new Vector2Int(-4, -3), range.min);
            Assert.AreEqual(new Vector2Int(4, 3), range.max);
            var segments = ObliqueGridDisplay.Lines(range).ToArray();
            Assert.AreEqual(16, segments.Length);
            var column = segments.Single(segment => segment.from.x == 0 && segment.to.x == 0);
            Assert.AreEqual(new Vector2(96, 192),
                (projection.Project(column.to) - projection.Project(column.from)) * 64);
        }

        [Test]
        public void ZoomedOutGridStillDrawsWithBoundedLineCount()
        {
            var range = new RectInt(-2000, -2000, 4000, 4000);
            var lines = ObliqueGridDisplay.Lines(range).ToArray();
            Assert.That(lines.Length, Is.InRange(2, 1026));
            Assert.True(lines.Any(line => line.from.x == 0 && line.to.x == 0));
        }

        [Test]
        public void GridOnlySuspensionDoesNotRemoveBrushCallbacks()
        {
            int before = ObliqueScenePass.NativeCount();
            try
            {
                ObliqueScenePass.Suspend(gridOnly: true);
                Assert.AreEqual(before - 1, ObliqueScenePass.NativeCount());
            }
            finally { ObliqueScenePass.Restore(); }
            Assert.AreEqual(before, ObliqueScenePass.NativeCount());
        }
    }
}
