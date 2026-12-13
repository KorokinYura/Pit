using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Economy
{
    /// <summary>
    /// One kind's deals of a tick (guidelines 4.2): their requests, with their lines copied into one list and each deal
    /// naming its range, so a system can order them by their content with a comparer over <see cref="Lines"/>.
    /// </summary>
    public struct DealLines<TRequest, TLine> : IDisposable
        where TRequest : unmanaged, IComponentData
        where TLine : unmanaged, IBufferElementData
    {
        public NativeArray<Deal<TRequest>> Deals;
        public NativeList<TLine> Lines;

        public DealLines(EntityQuery requests, BufferLookup<TLine> requestLines, Allocator allocator)
        {
            var entities = requests.ToEntityArray(Allocator.Temp);
            var data = requests.ToComponentDataArray<TRequest>(Allocator.Temp);
            Deals = new NativeArray<Deal<TRequest>>(entities.Length, allocator);
            Lines = new NativeList<TLine>(allocator);
            for (int i = 0; i < entities.Length; i++)
            {
                var own = requestLines[entities[i]];
                Deals[i] = new Deal<TRequest> { Request = data[i], Start = Lines.Length, Length = own.Length };
                Lines.AddRange(own.AsNativeArray());
            }

            entities.Dispose();
            data.Dispose();
        }

        public NativeArray<TLine> LinesOf(in Deal<TRequest> deal)
        {
            return Lines.AsArray().GetSubArray(deal.Start, deal.Length);
        }

        /// <summary>Orders the deals; the comparer reads their lines from <see cref="Lines"/>.</summary>
        public void Sort<TOrder>(TOrder order) where TOrder : unmanaged, IComparer<Deal<TRequest>>
        {
            Deals.Sort(order);
        }

        public void Dispose()
        {
            Deals.Dispose();
            Lines.Dispose();
        }
    }

    /// <summary>A deal's request and the range of its lines in <see cref="DealLines{TRequest, TLine}.Lines"/>.</summary>
    public struct Deal<TRequest> where TRequest : unmanaged
    {
        public TRequest Request;
        public int Start;
        public int Length;
    }
}
