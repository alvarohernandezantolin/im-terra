using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Un material de la librería <c>mdt.mtr</c> (spec 032b1, RF-3). Esqueleto de T0.2.</summary>
    public sealed class PavementMaterial
    {
        public int Color;
        public double Compaction = 1, Swelling = 1;
        public string Name = "", Code = "";
    }

    public sealed class MaterialLibrary
    {
        public readonly List<PavementMaterial> Items = new List<PavementMaterial>();
        public PavementMaterial FindByCode(string code) { throw new NotImplementedException(); }
        public PavementMaterial FindByName(string name) { throw new NotImplementedException(); }
    }

    public static class MtrFile
    {
        public static MaterialLibrary Read(string path) { throw new NotImplementedException(); }
        public static MaterialLibrary Parse(string text, string fileName) { throw new NotImplementedException(); }
    }

    /// <summary>Una capa de una sección del catálogo: abreviatura del material y espesor.</summary>
    public sealed class CatalogLayer
    {
        public string Code = "";
        public double Thickness;
    }

    public sealed class CatalogSection
    {
        public string Code = "";
        public readonly List<CatalogLayer> Layers = new List<CatalogLayer>();
        public double TotalThickness { get { throw new NotImplementedException(); } }
    }

    public sealed class FirmCatalog
    {
        public string Normative = "";
        public readonly List<CatalogSection> Sections = new List<CatalogSection>();
        public CatalogSection Find(string code) { throw new NotImplementedException(); }
    }

    public static class CatFile
    {
        public static FirmCatalog Read(string path) { throw new NotImplementedException(); }
        public static FirmCatalog Parse(string text, string fileName) { throw new NotImplementedException(); }
    }
}
