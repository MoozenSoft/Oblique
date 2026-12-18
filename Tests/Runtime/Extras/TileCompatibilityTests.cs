using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;

namespace Moozensoft.Oblique.Extras.Tests.PlayMode
{
    public class TileCompatibilityTests
    {
        private ObliqueGrid grid;
        private Tilemap map;
        private Sprite small, large;
        private readonly List<Object> assets = new();
        private readonly Vector3Int cell = Vector3Int.left;

        private T Create<T>() where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            assets.Add(asset);
            return asset;
        }

        [SetUp]
        public void SetUp()
        {
            grid = new GameObject("Grid", typeof(Grid), typeof(ObliqueGrid)).GetComponent<ObliqueGrid>();
            grid.TrySetSkew(new Vector2(.25f, 0));
            var layer = new GameObject("Layer");
            layer.transform.SetParent(grid.transform, false);
            map = layer.AddComponent<Tilemap>();
            layer.AddComponent<TilemapRenderer>();
            small = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * .5f, 1);
            large = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * .5f, .5f);
            assets.Add(small);
            assets.Add(large);
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(grid.gameObject);
            foreach (var asset in assets)
                Object.Destroy(asset);
            assets.Clear();
        }

        private void CheckView()
        {
            grid.RefreshRendering();
            var mesh = map.GetComponentsInChildren<MeshFilter>()
                .Single(v => v.GetComponent<MeshRenderer>().enabled && v.sharedMesh.bounds.center.x < 0);
            Assert.AreEqual(map.GetSprite(cell).bounds.size.x, mesh.sharedMesh.bounds.size.x, .001f);
        }

        private RuleTile Rule(RuleTile.TilingRuleOutput.OutputSprite output)
        {
            var tile = Create<RuleTile>();
            tile.m_DefaultSprite = small;
            var rule = new RuleTile.TilingRule { m_Output = output, m_Sprites = new[] { large, small } };
            rule.m_Neighbors = new List<int> { RuleTile.TilingRuleOutput.Neighbor.This };
            rule.m_NeighborPositions = new List<Vector3Int> { Vector3Int.right };
            tile.m_TilingRules.Add(rule);
            tile.UpdateNeighborPositions();
            return tile;
        }

        [Test]
        public void RuleRefreshesAcrossChunkBoundary()
        {
            var rule = Rule(RuleTile.TilingRuleOutput.OutputSprite.Single);
            map.SetTile(cell, rule);
            CheckView();
            map.SetTile(Vector3Int.zero, rule);
            Assert.AreSame(large, map.GetSprite(cell));
            CheckView();
            grid.TrySetSkew(new Vector2(-.25f, .125f));
            CheckView();
            map.SetTile(Vector3Int.zero, null);
            Assert.AreSame(small, map.GetSprite(cell));
            CheckView();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReprojectingPreservesRandomSpriteAndRuleTransform(bool mirror)
        {
            var rule = Rule(RuleTile.TilingRuleOutput.OutputSprite.Random);
            rule.m_TilingRules[0].m_RuleTransform = mirror
                ? RuleTile.TilingRuleOutput.Transform.MirrorX : RuleTile.TilingRuleOutput.Transform.Rotated;
            rule.UpdateNeighborPositions();
            var neighbour = cell + (mirror ? Vector3Int.left : Vector3Int.up);
            map.SetTile(neighbour, rule);
            map.SetTile(cell, rule);
            var matrix = map.GetTransformMatrix(cell);
            var sprite = map.GetSprite(cell);
            Assert.AreNotEqual(Matrix4x4.identity, matrix);
            Assert.AreEqual(mirror, matrix.determinant < 0);
            grid.RefreshRendering();
            grid.TrySetSkew(new Vector2(-.25f, .125f));
            grid.RefreshRendering();
            Assert.AreSame(sprite, map.GetSprite(cell));
            Assert.AreEqual(matrix, map.GetTransformMatrix(cell));
            Assert.AreSame(rule, map.GetTile(neighbour));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RuleOverridesUseResolvedSprite(bool advanced)
        {
            var rule = Rule(RuleTile.TilingRuleOutput.OutputSprite.Single);
            RuleOverrideTile replacement = advanced ? Create<AdvancedRuleOverrideTile>() : Create<RuleOverrideTile>();
            replacement.m_Tile = rule;
            replacement.m_InstanceTile = Create<RuleTile>();
            if (replacement is AdvancedRuleOverrideTile custom)
                custom.m_DefaultSprite = large;
            else
                replacement[small] = large;
            replacement.Override();
            map.SetTile(cell, replacement);
            Assert.AreSame(large, map.GetSprite(cell));
            CheckView();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FrameChangeRebuildsOnlyAnimatedDisplay(bool useRule)
        {
            if (useRule)
            {
                var rule = Rule(RuleTile.TilingRuleOutput.OutputSprite.Animation);
                map.SetTile(Vector3Int.zero, rule);
                map.SetTile(cell, rule);
            }
            else
            {
                var tile = Create<AnimatedTile>();
                tile.m_AnimatedSprites = new[] { small, large };
                tile.m_AnimationStartFrame = 2;
                map.SetTile(cell, tile);
            }
            Assert.AreEqual(2, map.GetAnimationFrameCount(cell));
            map.SetAnimationFrame(cell, 0);
            Assert.AreEqual(0, map.GetAnimationFrame(cell));
            CheckView();
            map.SetAnimationFrame(cell, 1);
            Assert.AreEqual(1, map.GetAnimationFrame(cell));
            CheckView();
            int frame = map.GetAnimationFrame(cell);
            grid.TrySetSkew(new Vector2(.125f, 0));
            CheckView();
            Assert.AreEqual(frame, map.GetAnimationFrame(cell));
            map.ClearAllTiles();
            grid.RefreshRendering();
            Assert.False(map.GetComponentsInChildren<MeshRenderer>().Any(r => r.enabled));
        }

        [UnityTest]
        public IEnumerator StartFrameAndTimeUseNativeFrameRate()
        {
            var tile = Create<AnimatedTile>();
            tile.m_AnimatedSprites = new[] { small, large };
            tile.m_AnimationStartFrame = 2;
            tile.m_AnimationStartTime = 0;
            map.animationFrameRate = 1;
            map.SetTile(cell, tile);
            CheckView();
            Assert.AreEqual(1, map.GetAnimationFrame(cell));
            Assert.AreSame(large, map.GetSprite(cell));
            yield return null;
            map.SetAnimationTime(cell, .25f);
            CheckView();
            Assert.AreEqual(0, map.GetAnimationFrame(cell));
            Assert.AreSame(small, map.GetSprite(cell));
        }

        [UnityTest]
        public IEnumerator PausedFrameSurvivesRefreshAndResume()
        {
            var tile = Create<AnimatedTile>();
            tile.m_AnimatedSprites = new[] { small, large };
            tile.m_AnimationStartFrame = 2;
            map.animationFrameRate = 8;
            map.SetTile(cell, tile);
            map.SetAnimationFrame(cell, 1);
            map.AddTileAnimationFlags(cell, TileAnimationFlags.PauseAnimation);
            CheckView();
            yield return new WaitForSecondsRealtime(.2f);
            CheckView();
            Assert.AreEqual(1, map.GetAnimationFrame(cell));
            map.RemoveTileAnimationFlags(cell, TileAnimationFlags.PauseAnimation);
            float deadline = Time.realtimeSinceStartup + 3;
            while (map.GetAnimationFrame(cell) == 1 && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                CheckView();
            }
            Assert.AreEqual(0, map.GetAnimationFrame(cell));
        }

        [UnityTest]
        public IEnumerator PlaybackFollowsNativeClock()
        {
            var camera = new GameObject("Camera", typeof(Camera)).GetComponent<Camera>();
            camera.transform.position = new Vector3(0, 0, -10);
            camera.orthographic = true;
            assets.Add(camera.gameObject);
            var tile = Create<AnimatedTile>();
            tile.m_AnimatedSprites = new[] { small, large };
            tile.m_MinSpeed = .8f;
            tile.m_MaxSpeed = 1.2f;
            map.animationFrameRate = 8;
            map.SetTile(cell, tile);
            map.SetAnimationFrame(cell, 0);
            int initial = map.GetAnimationFrame(cell);
            CheckView();
            float deadline = Time.realtimeSinceStartup + 3;
            do
            {
                yield return null;
                CheckView();
            } while (initial == map.GetAnimationFrame(cell) && Time.realtimeSinceStartup < deadline);
            Assert.AreNotEqual(initial, map.GetAnimationFrame(cell), "time=" + map.GetAnimationTime(cell));
        }
    }
}
