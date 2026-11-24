using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Unir, concatenar, comparar y ajustar a un longitudinal (spec 034a, RF-8 y RF-9). Esqueleto de T0.2.</summary>
    public static class CrossMerge
    {
        public static TraDocument Join(TraDocument first, TraDocument second, bool verticalSlopes) { throw new NotImplementedException("034a T7.1"); }
        public static TraDocument Concatenate(IList<TraDocument> docs) { throw new NotImplementedException("034a T7.2"); }
        public static ListingTable Compare(TraDocument a, TraDocument b) { throw new NotImplementedException("034a T7.2"); }
        public static TraDocument AdjustToProfile(TraDocument doc, LonDocument lon, bool moveWholeSection) { throw new NotImplementedException("034a T7.4"); }
    }

    /// <summary>Listados de un <c>.TRA</c> (spec 034a, RF-7). Esqueleto de T0.2.</summary>
    public static class CrossListing
    {
        public static ListingTable ByPk(TraDocument doc) { throw new NotImplementedException("034a T5.1"); }
    }
}
