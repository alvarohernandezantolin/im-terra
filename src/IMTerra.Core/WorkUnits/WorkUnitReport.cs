using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Una fila del informe de unidades de obra: una unidad (principal o complementaria) aplicada a un elemento (spec 032c, RF-7).</summary>
    public sealed class WorkUnitRow
    {
        /// <summary>«Capa» o «Entidad» y su nombre.</summary>
        public string Kind = "", Name = "";
        /// <summary>Capítulo de la unidad en la base (código y nombre; vacío si la base no la tiene).</summary>
        public string Chapter = "";
        public string Code = "", Description = "";
        public bool IsPrincipal;
        public WorkUnitMeasure Measure;
        /// <summary>Medición geométrica del elemento, su unidad («m3», «m2», «m», «ud»), densidad y dotación.</summary>
        public double Geometric, Density = 1, Dotation = 1;
        public string MeasureUnit = "";
        /// <summary>Total = medición geométrica × densidad × dotación [REF cap.16 p.35].</summary>
        public double Total;
        /// <summary>Unidad de la unidad de obra (la de la base) y precio por unidad (0 si la base no la tiene).</summary>
        public string Unit = "";
        public double Price;
        /// <summary>Factores de ACV de la unidad (null si no tiene).</summary>
        public AcvFactors Acv;

        /// <summary>Consumos y emisiones: Total × factor (NaN si la unidad no tiene ACV).</summary>
        public double Co2 { get { return Acv == null ? double.NaN : Total * Acv.Co2; } }
        public double Fuel { get { return Acv == null ? double.NaN : Total * Acv.Fuel; } }
        public double EnergyMJ { get { return Acv == null ? double.NaN : Total * Acv.EnergyMJ; } }
        public double EnergyKWh { get { return Acv == null ? double.NaN : Total * Acv.EnergyKWh; } }
        public double Water { get { return Acv == null ? double.NaN : Total * Acv.Water; } }
        public double Waste { get { return Acv == null ? double.NaN : Total * Acv.Waste; } }
        /// <summary>Importe = precio × Total (presupuesto).</summary>
        public double Amount { get { return Price * Total; } }
    }

    /// <summary>Resultado del informe: filas y avisos (unidades que no están en la base).</summary>
    public sealed class WorkUnitResult
    {
        public readonly List<WorkUnitRow> Rows = new List<WorkUnitRow>();
        public readonly List<string> Warnings = new List<string>();

        /// <summary>Filas con factores de ACV (informe de consumos y emisiones).</summary>
        public List<WorkUnitRow> ConsumptionRows { get { return Rows.Where(r => r.Acv != null).ToList(); } }

        /// <summary>Total de un consumo o emisión de las filas con ACV.</summary>
        public double SumAcv(Func<WorkUnitRow, double> pick) { return Rows.Where(r => r.Acv != null).Sum(pick); }
    }

    /// <summary>
    /// Informe de unidades de obra, de consumos y emisiones y base del presupuesto (spec 032c, RF-7 y RF-8): una fila por unidad (principal y complementarias) de cada elemento
    /// con la medición geométrica que pide la unidad, Total = medición × densidad × dotación y, de la base de precios y de ACV, capítulo, descripción, unidad, precio y factores.
    /// </summary>
    public static class WorkUnitReport
    {
        public static WorkUnitResult Build(IEnumerable<WorkUnitElement> elements, PriceBase prices, AcvBase acv)
        {
            if (elements == null) throw new ArgumentException("faltan los elementos");
            var res = new WorkUnitResult();
            var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in elements)
            {
                if (e.Assignment == null) continue;
                bool first = true;
                foreach (var u in e.Assignment.All())
                {
                    var c = prices == null ? null : prices.Find(u.Code);
                    if (c == null && missing.Add(u.Code))
                        res.Warnings.Add(prices == null ? "No hay base de precios: la unidad «" + u.Code + "» queda sin descripción ni precio." : "La unidad de obra «" + u.Code + "» no está en la base de precios.");
                    double g = e.Get(u.Measure);
                    var row = new WorkUnitRow
                    {
                        Kind = e.Kind, Name = e.Name, IsPrincipal = first, Code = u.Code, Measure = u.Measure,
                        Geometric = g, Density = u.Density, Dotation = u.Dotation, MeasureUnit = WorkUnitAssignment.MeasureUnit(u.Measure),
                        Total = g * u.Density * u.Dotation,
                        Description = c == null ? "" : c.Summary, Unit = c == null ? "" : c.Unit, Price = c == null ? 0 : c.Price,
                        Chapter = c == null || c.ChapterCode.Length == 0 ? "" : c.ChapterCode + " " + c.ChapterName,
                        Acv = acv == null ? null : acv.Find(u.Code)
                    };
                    res.Rows.Add(row);
                    first = false;
                }
            }
            return res;
        }
    }
}
