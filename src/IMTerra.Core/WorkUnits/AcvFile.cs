using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Factores de análisis de ciclo de vida (ACV) por unidad de medida de una unidad de obra (spec 032c, RF-2).</summary>
    public sealed class AcvFactors
    {
        public string Code = "";
        /// <summary>Emisión de CO₂ (kg), combustible (l), energía (MJ), energía (kWh), agua (l) y residuos (t).</summary>
        public double Co2, Fuel, EnergyMJ, EnergyKWh, Water, Waste;
    }

    /// <summary>Base de ACV leída de <c>acv.csv</c>.</summary>
    public sealed class AcvBase
    {
        readonly Dictionary<string, AcvFactors> _byCode = new Dictionary<string, AcvFactors>(StringComparer.OrdinalIgnoreCase);
        public readonly List<AcvFactors> Items = new List<AcvFactors>();

        internal void Add(AcvFactors f) { if (_byCode.ContainsKey(f.Code)) return; _byCode[f.Code] = f; Items.Add(f); }

        /// <summary>Factores de un código; null si no hay.</summary>
        public AcvFactors Find(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            AcvFactors f;
            return _byCode.TryGetValue(code.Trim(), out f) ? f : null;
        }
    }

    /// <summary>
    /// Lector de la base de ACV de MDT (<c>Config\es\BIM\acv.csv</c>; spec 032c, RF-2): cabecera y una fila por código, <c>código;CO2 kg;combustible l;energía MJ;energía kWh;agua l;residuos t</c>,
    /// con punto decimal. Las líneas vacías se ignoran.
    /// </summary>
    public static class AcvFile
    {
        public static AcvBase Read(string path) { return Parse(File.ReadAllText(path, Encoding.GetEncoding(1252)), path); }

        public static AcvBase Parse(string text, string fileName)
        {
            var b = new AcvBase();
            int ln = 0; bool header = true;
            foreach (string raw in (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                ln++;
                string l = raw.Trim();
                if (l.Length == 0) continue;
                if (header) { header = false; continue; }
                string[] f = l.Split(';');
                if (f.Length < 7) throw new RoadFormatException(fileName, ln, "se esperaban «código;CO2;combustible;energía MJ;energía kWh;agua;residuos»");
                string code = f[0].Trim();
                if (code.Length == 0) throw new RoadFormatException(fileName, ln, "fila sin código");
                b.Add(new AcvFactors
                {
                    Code = code,
                    Co2 = RoadText.ParseNumber(f[1].Trim(), fileName, ln, "emisión de CO2"),
                    Fuel = RoadText.ParseNumber(f[2].Trim(), fileName, ln, "consumo de combustible"),
                    EnergyMJ = RoadText.ParseNumber(f[3].Trim(), fileName, ln, "consumo de energía (MJ)"),
                    EnergyKWh = RoadText.ParseNumber(f[4].Trim(), fileName, ln, "consumo de energía (kWh)"),
                    Water = RoadText.ParseNumber(f[5].Trim(), fileName, ln, "consumo de agua"),
                    Waste = RoadText.ParseNumber(f[6].Trim(), fileName, ln, "residuos")
                });
            }
            return b;
        }
    }
}
