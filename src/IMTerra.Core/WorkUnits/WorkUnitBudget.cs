using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Una línea del presupuesto: una unidad de obra con su medición total y su importe (spec 032c, RF-9).</summary>
    public sealed class BudgetLine
    {
        public string Chapter = "", Code = "", Description = "", Unit = "";
        /// <summary>Elementos a los que se aplica (nombres sin repetir, separados por «; »).</summary>
        public string Source = "";
        /// <summary>Medición (suma de los Total de todas las filas de la unidad), precio por unidad e importe = precio × medición.</summary>
        public double Quantity, Price;
        public double Amount { get { return Price * Quantity; } }
    }

    /// <summary>Subtotal de un capítulo.</summary>
    public sealed class BudgetChapter
    {
        public string Code = "", Name = "";
        public readonly List<BudgetLine> Lines = new List<BudgetLine>();
        public double Subtotal { get { return Lines.Sum(l => l.Amount); } }
    }

    /// <summary>Presupuesto de ejecución material: capítulos con sus unidades de obra y el total general.</summary>
    public sealed class Budget
    {
        public readonly List<BudgetChapter> Chapters = new List<BudgetChapter>();
        public double Total { get { return Chapters.Sum(c => c.Subtotal); } }
        public IEnumerable<BudgetLine> Lines { get { return Chapters.SelectMany(c => c.Lines); } }
    }

    /// <summary>
    /// Presupuesto de ejecución material (spec 032c, RF-9; [REF cap.16 p.37]): una línea por código de unidad de obra con Medición = suma de los Total y
    /// Total = precio × medición, agrupadas por capítulo de la base (las que no tienen, en «Sin capítulo»), con subtotales y total general.
    /// </summary>
    public static class WorkUnitBudget
    {
        public const string NoChapter = "Sin capítulo";

        public static Budget Build(WorkUnitResult result)
        {
            if (result == null) throw new ArgumentException("falta el resultado");
            var budget = new Budget();
            var byChapter = new Dictionary<string, BudgetChapter>(StringComparer.Ordinal);
            var byCode = new Dictionary<string, BudgetLine>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in result.Rows)
            {
                BudgetLine line;
                if (!byCode.TryGetValue(r.Code, out line))
                {
                    line = new BudgetLine { Chapter = r.Chapter.Length == 0 ? NoChapter : r.Chapter, Code = r.Code, Description = r.Description, Unit = r.Unit.Length == 0 ? WorkUnitAssignment.MeasureUnit(r.Measure) : r.Unit, Price = r.Price };
                    byCode[r.Code] = line;
                    BudgetChapter ch;
                    if (!byChapter.TryGetValue(line.Chapter, out ch))
                    {
                        int sp = line.Chapter.IndexOf(' ');
                        ch = new BudgetChapter { Code = line.Chapter == NoChapter ? "SC" : line.Chapter.Substring(0, sp < 0 ? line.Chapter.Length : sp), Name = line.Chapter == NoChapter ? NoChapter : (sp < 0 ? "" : line.Chapter.Substring(sp + 1)) };
                        byChapter[line.Chapter] = ch;
                        budget.Chapters.Add(ch);
                    }
                    ch.Lines.Add(line);
                }
                line.Quantity += r.Total;
                if (r.Name.Length > 0 && !(";" + line.Source + ";").Contains(";" + r.Name + ";")) line.Source = line.Source.Length == 0 ? r.Name : line.Source + ";" + r.Name;
            }
            budget.Chapters.Sort((a, b) => string.CompareOrdinal(a.Code, b.Code));
            foreach (var c in budget.Chapters) c.Lines.Sort((a, b) => string.CompareOrdinal(a.Code, b.Code));
            return budget;
        }
    }

    /// <summary>Exportación del presupuesto a BC3 (FIEBDC-3/2012, cp1252; spec 032c, RF-9): raíz, capítulos, unidades de obra y descomposición con la medición como rendimiento.</summary>
    public static class Bc3Writer
    {
        public const string RootCode = "PRESUPUESTO##";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static string N(double v) { return v.ToString("0.######", Inv); }

        /// <summary>Quita lo que rompe un registro BC3 (barras, virgulillas y saltos de línea).</summary>
        static string Clean(string s)
        {
            string t = (s ?? "").Replace("|", " ").Replace("~", " ").Replace("\\", " ").Replace("\r", " ").Replace("\n", " ");
            while (t.Contains("  ")) t = t.Replace("  ", " ");
            return t.Trim();
        }

        static string ChapterCodeOf(BudgetChapter c) { return Clean(c.Code).Replace(" ", "_") + "#"; }

        public static string ToText(Budget b, string projectName, DateTime date)
        {
            if (b == null) throw new ArgumentException("falta el presupuesto");
            string d = date.ToString("ddMMyy", Inv);
            var sb = new StringBuilder();
            sb.Append("~V|IM-Terra|FIEBDC-3/2012|IM-Terra||ANSI||\r\n");
            sb.Append("~K|\\2\\3\\4\\2\\2\\2\\2\\EUR\\|0|\r\n");
            sb.Append("~C|").Append(RootCode).Append("||").Append(Clean(string.IsNullOrWhiteSpace(projectName) ? "PRESUPUESTO DE EJECUCIÓN MATERIAL" : projectName)).Append('|').Append(N(b.Total)).Append('|').Append(d).Append("|0|\r\n");
            sb.Append("~D|").Append(RootCode).Append('|');
            foreach (var c in b.Chapters) sb.Append(ChapterCodeOf(c).TrimEnd('#')).Append("\\1\\1\\");
            sb.Append("|\r\n");
            var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in b.Chapters)
            {
                sb.Append("~C|").Append(ChapterCodeOf(c)).Append("||").Append(Clean(c.Name)).Append('|').Append(N(c.Subtotal)).Append('|').Append(d).Append("|0|\r\n");
                sb.Append("~D|").Append(ChapterCodeOf(c)).Append('|');
                foreach (var l in c.Lines) sb.Append(Clean(l.Code)).Append("\\1\\").Append(N(l.Quantity)).Append('\\');
                sb.Append("|\r\n");
                foreach (var l in c.Lines)
                    if (written.Add(l.Code))
                        sb.Append("~C|").Append(Clean(l.Code)).Append('|').Append(Clean(l.Unit)).Append('|').Append(Clean(l.Description)).Append('|').Append(N(l.Price)).Append('|').Append(d).Append("|0|\r\n");
            }
            return sb.ToString();
        }

        public static void Write(string path, Budget b, string projectName, DateTime date)
        {
            File.WriteAllText(path, ToText(b, projectName, date), Encoding.GetEncoding(1252));
        }
    }
}
