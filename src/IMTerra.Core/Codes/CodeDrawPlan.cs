using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Bloque que se inserta en un punto (código de tipo <c>P</c> con bloque en planta).</summary>
    public class CodeSymbol
    {
        public CodeEntry Entry;
        public PointRecord Point;
        /// <summary>Código real que lo originó.</summary>
        public string Code = "";
        /// <summary>Escala con la que se inserta: factor de planta de la BDC × (escala de bloques / 1000).</summary>
        public double Scale = 1;
    }

    /// <summary>Un código y el número de puntos que lo llevan (para el informe).</summary>
    public class CodeCount
    {
        public string Code = "";
        public int Points;
    }

    /// <summary>Resultado de preparar el dibujo por códigos, para mostrarlo al usuario (spec 010, RF-12).</summary>
    public class CodeReport
    {
        /// <summary>Códigos que no están en la BDC y no se dibujan.</summary>
        public List<CodeCount> Unknown = new List<CodeCount>();
        /// <summary>Códigos cuya fila de la BDC es de un tipo que no se dibuja todavía (bloques de 2 y 3 puntos, desconocidos).</summary>
        public List<CodeCount> Unsupported = new List<CodeCount>();
        public List<string> Warnings = new List<string>();
        public int PointsRead, PointsSelected, Excluded;
        public int LinesDrawn, ClosedLines, Arcs, SymbolsDrawn;
        /// <summary>Líneas de un solo vértice que se descartaron.</summary>
        public int DiscardedLines;
    }

    /// <summary>Todo lo que hay que dibujar, sin CAD: líneas con sus vértices, símbolos con su escala e informe.</summary>
    public class CodeDrawPlan
    {
        public List<CodeLine> Lines = new List<CodeLine>();
        public List<CodeSymbol> Symbols = new List<CodeSymbol>();
        public CodeReport Report = new CodeReport();
        /// <summary>Capas de las filas de la BDC (de línea o de bloque) de los códigos de los puntos procesados, sin repetir: las que limpia «Borrar capas».</summary>
        public HashSet<string> Layers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    public class CodePlanOptions
    {
        public bool UseSuffixes = true, UsePrefixes = true, AlphaSets;
        public CodeSuffixes Suffixes = new CodeSuffixes();
        /// <summary>Número inicial y final (vacío = sin límite).</summary>
        public string From, To;
        /// <summary>Código de una fila de la BDC; vacío = todos.</summary>
        public string OnlyCode;
        /// <summary>Escala de bloques del diálogo de el programa de referencia (por defecto 1000); un valor no válido se sustituye por 1000.</summary>
        public double BlockScale = 1000;
        public bool BuildArcs = true;
    }

    /// <summary>Prepara el dibujo por códigos (spec 010): selecciona los puntos, construye líneas y símbolos y redacta el informe. Sin referencias de CAD.</summary>
    public static class CodePlanner
    {
        public static CodeDrawPlan Build(IEnumerable<PointRecord> points, IList<CodeEntry> table, CodePlanOptions options)
        {
            var o = options ?? new CodePlanOptions();
            var plan = new CodeDrawPlan();
            var rep = plan.Report;

            double scale = o.BlockScale;
            if (double.IsNaN(scale) || double.IsInfinity(scale) || scale <= 0)
            {
                scale = 1000;
                rep.Warnings.Add("La escala de bloques no es válida: se usa 1000.");
            }
            var all = (points ?? new PointRecord[0]).Where(p => p != null).ToList();
            rep.PointsRead = all.Count;

            var sel = PointSelector.Select(all, o.From, o.To, o.AlphaSets);
            rep.Warnings.AddRange(sel.Warnings);
            rep.Excluded = sel.Excluded;
            rep.PointsSelected = sel.Sets.Sum(s => s.Points.Count);

            string only = string.IsNullOrWhiteSpace(o.OnlyCode) ? null : o.OnlyCode.Trim();
            var resolver = new CodeResolver(table, o.Suffixes, o.UsePrefixes);
            var lineOpts = new LineBuildOptions { UseSuffixes = o.UseSuffixes, BuildArcs = o.BuildArcs, OnlyCode = only };
            var unknown = new Dictionary<string, CodeCount>(StringComparer.OrdinalIgnoreCase);
            var unsupported = new Dictionary<string, CodeCount>(StringComparer.OrdinalIgnoreCase);

            foreach (var set in sel.Sets)
            {
                plan.Lines.AddRange(LineBuilder.Build(set.Points, resolver, lineOpts, out int discarded));
                rep.DiscardedLines += discarded;
                foreach (var p in set.Points)
                {
                    foreach (var part in resolver.Resolve(p.Code))
                    {
                        if (part.Entry == null)
                        {
                            if (only == null) Count(unknown, part.Code);
                            continue;
                        }
                        if (only != null && !string.Equals(part.Entry.Code, only, StringComparison.OrdinalIgnoreCase)) continue;
                        if ((part.Entry.Kind == CodeKind.Line || part.Entry.Kind == CodeKind.Block) && !string.IsNullOrWhiteSpace(part.Entry.Layer)) plan.Layers.Add(part.Entry.Layer.Trim());
                        switch (part.Entry.Kind)
                        {
                            case CodeKind.Block:
                                plan.Symbols.Add(new CodeSymbol { Entry = part.Entry, Point = p, Code = part.Code, Scale = part.Entry.ScalePlan * scale / 1000.0 });
                                break;
                            case CodeKind.Line: break;
                            default: Count(unsupported, part.Code); break;
                        }
                    }
                }
            }
            rep.Unknown = unknown.Values.ToList();
            rep.Unsupported = unsupported.Values.ToList();
            rep.LinesDrawn = plan.Lines.Count;
            rep.ClosedLines = plan.Lines.Count(l => l.Closed);
            rep.Arcs = plan.Lines.Sum(l => l.ArcSegments / 2);
            rep.SymbolsDrawn = plan.Symbols.Count;
            return plan;
        }

        static void Count(Dictionary<string, CodeCount> d, string code)
        {
            if (!d.TryGetValue(code, out var c)) d[code] = c = new CodeCount { Code = code.ToUpperInvariant() };
            c.Points++;
        }
    }
}
