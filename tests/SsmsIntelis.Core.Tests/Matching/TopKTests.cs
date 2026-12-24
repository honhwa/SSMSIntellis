using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Matching;
using Xunit;

namespace SsmsIntelis.Core.Tests.Matching
{
    public class TopKTests
    {
        private struct Item
        {
            public int Id;
            public string Name;
        }

        private sealed class ById : IComparer<Item>
        {
            public int Compare(Item x, Item y) => x.Id.CompareTo(y.Id);
        }

        private static Item I(int id) => new Item { Id = id, Name = "n" + id };

        [Fact]
        public void KeepsBestK_DescendingScore()
        {
            var t = new TopK<Item>(3);
            try
            {
                for (int i = 0; i < 10; i++)
                {
                    var it = I(i);
                    t.Offer(i * 10, in it);
                }

                Assert.Equal(3, t.Count);
                var d = new (int Score, Item Payload)[3];
                t.DrainSorted(d, new ById());
                Assert.Equal(new[] { 90, 80, 70 }, new[] { d[0].Score, d[1].Score, d[2].Score });
                Assert.Equal(9, d[0].Payload.Id);
            }
            finally
            {
                t.Dispose();
            }
        }

        [Fact]
        public void FewerThanK_AllKept()
        {
            var t = new TopK<Item>(10);
            var a = I(1);
            var b = I(2);
            t.Offer(5, in a);
            t.Offer(7, in b);
            Assert.Equal(2, t.Count);
            var d = new (int Score, Item Payload)[10];
            t.DrainSorted(d, new ById());
            Assert.Equal(7, d[0].Score);
            Assert.Equal(5, d[1].Score);
            t.Dispose();
        }

        [Fact]
        public void Ties_AreSortedByComparer()
        {
            var t = new TopK<Item>(5, new ById());
            foreach (int id in new[] { 4, 1, 3, 2, 0 })
            {
                var it = I(id);
                t.Offer(10, in it);
            }

            var d = new (int Score, Item Payload)[5];
            t.DrainSorted(d, new ById());
            for (int i = 0; i < 5; i++)
            {
                Assert.Equal(i, d[i].Payload.Id);
            }

            t.Dispose();
        }

        [Fact]
        public void BoundaryTies_AreIndependentOfOfferOrder()
        {
            int[][] orders = { new[] { 0, 1, 2, 3, 4, 5 }, new[] { 5, 4, 3, 2, 1, 0 }, new[] { 3, 0, 5, 1, 4, 2 } };
            foreach (var order in orders)
            {
                var t = new TopK<Item>(3, new ById());
                foreach (int id in order)
                {
                    var it = I(id);
                    t.Offer(1, in it);
                }

                var d = new (int Score, Item Payload)[3];
                t.DrainSorted(d, new ById());
                Assert.Equal(new[] { 0, 1, 2 }, new[] { d[0].Payload.Id, d[1].Payload.Id, d[2].Payload.Id });
                t.Dispose();
            }
        }

        [Fact]
        public void ZeroCapacity_KeepsNothing()
        {
            var t = new TopK<Item>(0);
            var a = I(1);
            t.Offer(5, in a);
            Assert.Equal(0, t.Count);
            t.Dispose();
        }

        [Fact]
        public void DefaultStruct_IsSafe()
        {
            var t = default(TopK<Item>);
            var a = I(1);
            t.Offer(5, in a);
            Assert.Equal(0, t.Count);
            t.DrainSorted(new (int Score, Item Payload)[1], new ById());
            t.Dispose();
        }

        [Fact]
        public void Dispose_Twice_IsSafe()
        {
            var t = new TopK<Item>(2);
            t.Dispose();
            t.Dispose();
            Assert.Equal(0, t.Count);
        }

        [Fact]
        public void SmallDestination_Throws()
        {
            var t = new TopK<Item>(2);
            var a = I(1);
            t.Offer(1, in a);
            var d = new (int Score, Item Payload)[0];
            Assert.Throws<ArgumentException>(() => t.DrainSorted(d, new ById()));
            t.Dispose();
        }

        [Fact]
        public void RandomizedMatchesFullSort()
        {
            var rnd = new Random(42);
            var scores = new int[500];
            var t = new TopK<Item>(20, new ById());
            for (int i = 0; i < scores.Length; i++)
            {
                scores[i] = rnd.Next(0, 50);
                var it = I(i);
                t.Offer(scores[i], in it);
            }

            var all = new List<(int Score, int Id)>();
            for (int i = 0; i < scores.Length; i++)
            {
                all.Add((scores[i], i));
            }

            all.Sort((x, y) => x.Score != y.Score ? y.Score.CompareTo(x.Score) : x.Id.CompareTo(y.Id));
            var d = new (int Score, Item Payload)[20];
            t.DrainSorted(d, new ById());
            for (int i = 0; i < 20; i++)
            {
                Assert.Equal(all[i].Score, d[i].Score);
                Assert.Equal(all[i].Id, d[i].Payload.Id);
            }

            t.Dispose();
        }

        [Fact]
        public void Offer_Allocates_Nothing()
        {
#if NET10_0_OR_GREATER
            var t = new TopK<Item>(50, new ById());
            var it = I(1);
            for (int i = 0; i < 200; i++)
            {
                t.Offer(i, in it);
            }

            // Warm up with the measured loop itself, so tiered-JIT/OSR recompilation of Offer
            // happens before measuring (it flaked once under full-suite load).
            for (int w = 0; w < 3; w++)
            {
                for (int i = 0; i < 10000; i++)
                {
                    t.Offer((i * 7919) % 1000, in it);
                }
            }

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 10000; i++)
            {
                t.Offer((i * 7919) % 1000, in it);
            }

            long after = GC.GetAllocatedBytesForCurrentThread();
            Assert.Equal(0, after - before);
            t.Dispose();
#endif
        }
    }
}
