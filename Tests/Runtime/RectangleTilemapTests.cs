using NUnit.Framework;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Moozensoft.Oblique.Tests.PlayMode
{
    public class RectangleTilemapTests
    {
        [Test]
        public void NativeGridPicksTileAtNegativeCellCenter()
        {
            var root = new GameObject("Grid", typeof(Grid));
            var tile = ScriptableObject.CreateInstance<Tile>();
            try
            {
                root.GetComponent<Grid>().cellSize = new Vector3(1f, 0.5f, 1f);
                var layer = new GameObject("Tilemap");
                layer.transform.SetParent(root.transform, false);
                var map = layer.AddComponent<Tilemap>();
                var cell = new Vector3Int(-1, 0, 0);
                map.SetTile(cell, tile);

                var center = map.GetCellCenterWorld(cell);
                Assert.That(center, Is.EqualTo(new Vector3(-0.5f, 0.25f, 0f)));
                Assert.That(map.GetTile(map.WorldToCell(center)), Is.SameAs(tile));
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(tile);
            }
        }
    }
}
