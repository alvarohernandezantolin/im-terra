using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Un movimiento tal como se guarda en el fichero: la operación, no su resultado (se reproduce al leer).</summary>
    public sealed class MassMoveOp
    {
        /// <summary>«vertedero», «acopio» o «compensar».</summary>
        public string Kind = "";
        public string From = "", To = "";
    }

    /// <summary>
    /// Proyecto del diagrama de masas (spec 044, RF-7): tramos con los factores aplicados, intervalo del eje y el estado de vertederos, acopios,
    /// costes y movimientos. Es lo que guarda el <c>.DMS</c>.
    /// </summary>
    public sealed class MassProject
    {
        public MassOptions Options = new MassOptions();
        public List<MassStretch> Stretches = new List<MassStretch>();
        public double PkMin, PkMax;
        public MassModel Model = new MassModel();
        public List<MassMoveOp> Ops = new List<MassMoveOp>();
        public readonly List<string> Warnings = new List<string>();
        /// <summary>Se leyó de un <c>.DMS</c> de el programa de referencia (binario): no se debe sobrescribir con el texto de IM-Terra.</summary>
        public bool FromRefFile;

        /// <summary>Proyecto nuevo con los bloques calculados de los tramos.</summary>
        public static MassProject Create(IList<MassStretch> stretches, MassOptions o, double pkMin, double pkMax)
        {
            var p = new MassProject { Options = o ?? new MassOptions(), PkMin = pkMin, PkMax = pkMax };
            p.Stretches.AddRange(stretches);
            p.Model = new MassModel(MassBlocks.Build(p.Stretches), pkMin, pkMax);
            return p;
        }

        /// <summary>Aplica una operación al modelo y la apunta para guardarla.</summary>
        public MassMove Apply(string kind, string from, string to)
        {
            MassMove m;
            switch (kind)
            {
                case "vertedero": m = Model.ToDump(from, to); break;
                case "acopio": m = Model.FromStock(from, to); break;
                case "compensar": m = Model.Compensate(from, to); break;
                default: throw new MassException("Tipo de movimiento desconocido: " + kind);
            }
            Ops.Add(new MassMoveOp { Kind = kind, From = from, To = to });
            return m;
        }

        /// <summary>Borra el movimiento y su operación guardada.</summary>
        public bool Remove(int id)
        {
            int idx = Model.Moves.FindIndex(m => m.Id == id);
            if (idx < 0) return false;
            Model.Remove(id);
            if (idx < Ops.Count) Ops.RemoveAt(idx);
            return true;
        }

        public void Clear() { Model.Clear(); Ops.Clear(); }
    }

    /// <summary>
    /// Fichero <c>.DMS</c> (spec 044, RF-7). El de IM-Terra es <b>texto</b> con la firma <c>IMTERRA-DMS 1</c>; el de el programa de referencia es un volcado binario de memoria
    /// sin documentar [APP; Referencias <c>formato_DMS.md</c>] del que solo se leen, de mejor esfuerzo, los registros de perfil y los vertederos.
    /// </summary>
    public static class DmsFile
    {
        const string Signature = "IMTERRA-DMS 1";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static string N(double v) { return v.ToString("R", Inv); }

        public static void Write(string path, MassProject p)
        {
            var sb = new StringBuilder();
            sb.AppendLine(Signature);
            sb.AppendLine("FACTORES\t" + N(p.Options.CutFactor) + "\t" + N(p.Options.FillFactor));
            sb.AppendLine("EJE\t" + N(p.PkMin) + "\t" + N(p.PkMax));
            foreach (var s in p.Stretches) sb.AppendLine("TRAMO\t" + N(s.PkStart) + "\t" + N(s.Pk) + "\t" + N(s.Cut) + "\t" + N(s.Fill));
            foreach (var d in p.Model.Dumps) sb.AppendLine("VERTEDERO\t" + d.Name + "\t" + N(d.Pk) + "\t" + N(d.Offset) + "\t" + N(d.Capacity));
            foreach (var a in p.Model.Stocks) sb.AppendLine("ACOPIO\t" + a.Name + "\t" + N(a.Pk) + "\t" + N(a.Offset) + "\t" + N(a.Capacity));
            foreach (var c in p.Model.Costs.Nodes) sb.AppendLine("COSTE\t" + N(c[0]) + "\t" + N(c[1]));
            foreach (var o in p.Ops) sb.AppendLine("MOVIMIENTO\t" + o.Kind + "\t" + o.From + "\t" + o.To);
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }

        public static MassProject Read(string path)
        {
            var bytes = File.ReadAllBytes(path);
            string head = Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, Signature.Length));
            if (head == Signature) return ReadText(Encoding.UTF8.GetString(bytes));
            return ReadRefFile(bytes);
        }

        static MassProject ReadText(string text)
        {
            var p = new MassProject();
            var costs = new CostTable();
            double pkMin = 0, pkMax = 0;
            var sites = new List<string[]>();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line == Signature) continue;
                var f = line.Split('\t');
                Func<int, double> d = i => double.Parse(f[i], Inv);
                try
                {
                    switch (f[0])
                    {
                        case "FACTORES": p.Options = new MassOptions { CutFactor = d(1), FillFactor = d(2) }; break;
                        case "EJE": pkMin = d(1); pkMax = d(2); break;
                        case "TRAMO": p.Stretches.Add(new MassStretch { PkStart = d(1), Pk = d(2), Cut = d(3), Fill = d(4) }); break;
                        case "VERTEDERO": case "ACOPIO": sites.Add(f); break;
                        case "COSTE": costs.Nodes.Add(new[] { d(1), d(2) }); break;
                        case "MOVIMIENTO": p.Ops.Add(new MassMoveOp { Kind = f[1], From = f[2], To = f[3] }); break;
                        default: p.Warnings.Add("Línea desconocida: " + f[0]); break;
                    }
                }
                catch (Exception e) when (e is FormatException || e is IndexOutOfRangeException) { p.Warnings.Add("Línea ilegible: " + line); }
            }
            p.PkMin = pkMin; p.PkMax = pkMax;
            p.Model = new MassModel(MassBlocks.Build(p.Stretches), pkMin, pkMax);
            if (costs.Nodes.Count > 0) p.Model.Costs = costs;
            foreach (var s in sites)
                p.Model.AddSite(s[0] == "VERTEDERO", s[1], double.Parse(s[2], Inv), double.Parse(s[3], Inv), double.Parse(s[4], Inv));
            var ops = p.Ops.ToList();
            p.Ops.Clear();
            foreach (var o in ops) p.Apply(o.Kind, o.From, o.To);
            return p;
        }

        /// <summary>
        /// Lectura de mejor esfuerzo de un <c>.DMS</c> de el programa de referencia: la tabla de registros de 40 B (PK, volumen neto con signo) y los vertederos del final
        /// (entero con su número y 37 B cada uno: nombre de 5 B, capacidad, disponible, PK y desplazamiento). Los volúmenes ya llevan los factores de el programa de referencia.
        /// </summary>
        static MassProject ReadRefFile(byte[] d)
        {
            var p = new MassProject { FromRefFile = true };
            var rows = new List<double[]>();
            for (int o = 0; o + 120 < d.Length && rows.Count == 0; o++)
            {
                if (Math.Abs(BitConverter.ToDouble(d, o) - 5.0) > 1e-9 || Math.Abs(BitConverter.ToDouble(d, o + 40) - 10.0) > 1e-9 || Math.Abs(BitConverter.ToDouble(d, o + 80) - 15.0) > 1e-9) continue;
                var cand = new List<double[]>();
                int q = o - 40;
                while (q + 40 <= d.Length)
                {
                    double pk = BitConverter.ToDouble(d, q);
                    if (cand.Count > 0 && pk <= cand[cand.Count - 1][0] + 1e-9 && !(cand.Count == 1 && pk > 0)) break;
                    if (double.IsNaN(pk) || pk < 0 || pk > 1e7) break;
                    cand.Add(new[] { pk, BitConverter.ToDouble(d, q + 8) });
                    q += 40;
                }
                if (cand.Count > 30) { rows = cand; p.Warnings.Add("Fichero de el programa de referencia: se leen " + rows.Count + " registros de perfil (los volúmenes ya llevan sus factores)."); }
            }
            if (rows.Count < 2) throw new IOException("No es un fichero de diagrama de masas de IM-Terra ni se reconocen los registros de perfil del de el programa de referencia.");
            p.Options = new MassOptions();
            for (int k = 1; k < rows.Count; k++)
            {
                double net = rows[k][1];
                p.Stretches.Add(new MassStretch { PkStart = rows[k - 1][0], Pk = rows[k][0], Cut = net > 0 ? net : 0, Fill = net < 0 ? -net : 0 });
            }
            p.PkMin = rows[0][0]; p.PkMax = rows[rows.Count - 1][0];
            p.Model = new MassModel(MassBlocks.Build(p.Stretches), p.PkMin, p.PkMax);
            // vertederos al final del fichero (antes de 4 bytes de cierre)
            for (int n = 20; n >= 1; n--)
            {
                int start = d.Length - 37 * n - 8; // entero con el número, los registros y 4 bytes finales
                if (start < 0 || BitConverter.ToInt32(d, start) != n) continue;
                var found = new List<MassSite>();
                for (int i = 0; i < n; i++)
                {
                    int o = start + 4 + 37 * i;
                    int len = 0; while (len < 5 && d[o + len] >= 32 && d[o + len] < 127) len++;
                    string name = Encoding.ASCII.GetString(d, o, len);
                    double cap = BitConverter.ToDouble(d, o + 5), avail = BitConverter.ToDouble(d, o + 13), pk = BitConverter.ToDouble(d, o + 21), off = BitConverter.ToDouble(d, o + 29);
                    if (name.Length == 0 || !(cap > 0) || double.IsNaN(avail) || double.IsNaN(pk) || double.IsNaN(off)) { found = null; break; }
                    found.Add(new MassSite { Name = name, Capacity = cap, Available = avail, Pk = pk, Offset = off });
                }
                if (found != null) { p.Model.Dumps.AddRange(found); p.Warnings.Add("Fichero de el programa de referencia: " + found.Count + " vertedero(s)."); break; }
            }
            return p;
        }
    }
}
