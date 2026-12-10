using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Masonry.Tests
{
    public sealed class BorderPlanTests
    {
        const float G = 12f;

        // Style 0 = fence between different pieces, 1 = wall at the outside.
        static BorderPlan Plan(List<BorderCell> cells, List<BorderSocket> sockets = null) =>
            BorderPlan.Compute(cells, sockets, G, (a, b) => b < 0 ? 1 : 0, s => s == 1 ? 10 : 0);

        static int Drawn(BorderPlan plan)
        {
            int n = 0;
            foreach (var e in plan.Edges)
                if (e.Drawn)
                    n++;
            return n;
        }

        [Test]
        public void CompoundPieceIsOpenInside()
        {
            var cells = new List<BorderCell>();
            for (int x = 0; x < 2; x++)
                for (int z = 0; z < 2; z++)
                    cells.Add(new BorderCell(0, new Vector3(x * G, 0f, z * G)));
            var plan = Plan(cells);
            Assert.AreEqual(8, Drawn(plan), "only the 8 outer edges of a 2x2 piece");
            Assert.AreEqual(4, plan.Edges.FindAll(e => e.inside).Count);
        }

        [Test]
        public void PostShapes()
        {
            // Two pieces side by side: corners at the four outer corners, tees where the shared edge meets the outside.
            var cells = new List<BorderCell> { new(0, Vector3.zero), new(1, new Vector3(G, 0f, 0f)) };
            var plan = Plan(cells);
            Assert.AreEqual(7, Drawn(plan));
            int corners = plan.Posts.FindAll(p => p.shape == PostShape.Corner).Count;
            int tees = plan.Posts.FindAll(p => p.shape == PostShape.Tee).Count;
            Assert.AreEqual(4, corners);
            Assert.AreEqual(2, tees);
            // Where the fence meets the wall, the wall (higher priority) supplies the post.
            foreach (var p in plan.Posts.FindAll(p => p.shape == PostShape.Tee))
                Assert.AreEqual(1, p.style);
        }

        [Test]
        public void ShapeYawPointsAlongEdges()
        {
            // Corner with edges east and north: yaw 0 (local +X east, +Z north).
            Assert.AreEqual((PostShape.Corner, 0f), BorderPlan.Shape(2, 0b0011));
            // Corner with edges north and west: local +X must point north = yaw 270.
            Assert.AreEqual((PostShape.Corner, 270f), BorderPlan.Shape(2, 0b0110));
            // Tee missing south: stem north = local +Z, so local +X east = yaw 0.
            Assert.AreEqual((PostShape.Tee, 0f), BorderPlan.Shape(3, 0b0111));
            Assert.AreEqual((PostShape.Straight, 270f), BorderPlan.Shape(2, 0b1010));
            Assert.AreEqual((PostShape.End, 180f), BorderPlan.Shape(1, 0b0100));
        }

        [Test]
        public void SocketsOpenGapsOnce()
        {
            var cells = new List<BorderCell> { new(0, Vector3.zero), new(1, new Vector3(G, 0f, 0f)) };
            var door = new Vector3(G / 2f, 0f, 2f);
            var sockets = new List<BorderSocket>
            {
                new(0, door, OpeningKind.Open),
                new(1, door, OpeningKind.Door),
                new(0, new Vector3(-G / 2f, 0f, 0f), OpeningKind.Closed),
            };
            var plan = Plan(cells, sockets);
            var shared = plan.Edges.Find(e => e.pieceB >= 0 && !e.inside);
            Assert.AreEqual(1, shared.openings.Count);
            Assert.AreEqual(OpeningKind.Door, shared.openings[0].kind);
            Assert.AreEqual(G / 2f + 2f, shared.openings[0].at, 0.01f);
        }
    }
}
