using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Un perfil de una matriz vinculada: su posición en el dibujo y las entidades que lo forman (manejadores en hexadecimal).</summary>
    public sealed class CrossLinkProfile
    {
        public int Number;
        public double Pk, AxisX, AxisY, AxisZ, MinOffset, MaxOffset;
        public List<string> Handles = new List<string>();
    }

    /// <summary>
    /// Vínculo de una matriz dibujada con su <c>.TRA</c> (spec 034b, RF-11): título, ficheros, posición, escala y, por perfil, sus entidades. Se guarda
    /// como texto (un <c>Xrecord</c> por matriz en el dibujo) y permite buscar por título y PK, proyectar sobre los perfiles y borrarlos aunque se
    /// haya copiado o movido la matriz (las entidades se localizan por manejador, no por posición).
    /// </summary>
    public sealed class CrossLink
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public string Title = "", TraPath = "", AxisPath = "";
        public double OriginX, OriginY, CellLength, CellHeight, Scale = 1;
        public int Rows, Columns;
        public bool Inverted;
        public List<CrossLinkProfile> Profiles = new List<CrossLinkProfile>();
        /// <summary>Manejadores de las entidades generales de la matriz (título y escala), que no son de ningún perfil.</summary>
        public List<string> General = new List<string>();

        /// <summary>Vínculo de una matriz recién calculada; los manejadores se rellenan al crear las entidades.</summary>
        public static CrossLink From(string title, string traPath, string axisPath, CrossLayoutInfo L, CrossDrawOptions o, XYZ origin)
        {
            var link = new CrossLink
            {
                Title = title, TraPath = traPath ?? "", AxisPath = axisPath ?? "", OriginX = origin.X, OriginY = origin.Y,
                CellLength = L.CellLength, CellHeight = L.CellHeight, Rows = L.Rows, Columns = L.Columns, Inverted = o.Order == DrawOrder.Inverted,
                Scale = o.VScale > 0 ? o.HScale / o.VScale : 1
            };
            foreach (var d in CrossProject.Drawn(L, o))
                link.Profiles.Add(new CrossLinkProfile { Number = d.Number, Pk = d.Pk, AxisX = d.AxisX, AxisY = d.AxisY, AxisZ = d.AxisZ, MinOffset = d.MinOffset, MaxOffset = d.MaxOffset });
            return link;
        }

        public List<DrawnProfile> ToDrawn()
        {
            return Profiles.Select(p => new DrawnProfile { Number = p.Number, Pk = p.Pk, AxisX = p.AxisX, AxisY = p.AxisY, AxisZ = p.AxisZ, Scale = Scale, MinOffset = p.MinOffset, MaxOffset = p.MaxOffset }).ToList();
        }

        /// <summary>Perfiles cuyo PK está en la lista (con tolerancia); lista vacía = todos.</summary>
        public List<CrossLinkProfile> ByPk(IEnumerable<double> pks, double tolerance)
        {
            var list = pks == null ? new List<double>() : pks.ToList();
            if (list.Count == 0) return Profiles.ToList();
            return Profiles.Where(p => list.Any(k => Math.Abs(k - p.Pk) <= tolerance)).ToList();
        }

        /// <summary>Matrices con ese título (sin distinguir mayúsculas); título vacío = todas.</summary>
        public static List<CrossLink> Find(IEnumerable<CrossLink> links, string title)
        {
            return links.Where(l => string.IsNullOrWhiteSpace(title) || string.Equals(l.Title, title.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        }

        /// <summary>Quita los perfiles pedidos del vínculo y devuelve sus manejadores (a borrar del dibujo).</summary>
        public List<string> Remove(IEnumerable<double> pks, double tolerance)
        {
            var gone = ByPk(pks, tolerance);
            var handles = gone.SelectMany(p => p.Handles).ToList();
            foreach (var p in gone) Profiles.Remove(p);
            return handles;
        }

        static string D(double v) { return v.ToString("R", Inv); }

        public string ToText()
        {
            var sb = new StringBuilder();
            sb.Append("ITTRADIB 1\n");
            sb.Append("Title=").Append(Title.Replace("\n", " ")).Append('\n');
            sb.Append("Tra=").Append(TraPath).Append('\n').Append("Axis=").Append(AxisPath).Append('\n');
            sb.Append("Origin=").Append(D(OriginX)).Append(';').Append(D(OriginY)).Append('\n');
            sb.Append("Cell=").Append(D(CellLength)).Append(';').Append(D(CellHeight)).Append(';').Append(D(Scale)).Append('\n');
            sb.Append("Grid=").Append(Rows).Append(';').Append(Columns).Append(';').Append(Inverted ? 1 : 0).Append('\n');
            if (General.Count > 0) sb.Append("G=").Append(string.Join(",", General)).Append('\n');
            foreach (var p in Profiles)
                sb.Append("P=").Append(p.Number).Append(';').Append(D(p.Pk)).Append(';').Append(D(p.AxisX)).Append(';').Append(D(p.AxisY)).Append(';').Append(D(p.AxisZ)).Append(';')
                  .Append(D(p.MinOffset)).Append(';').Append(D(p.MaxOffset)).Append(';').Append(string.Join(",", p.Handles)).Append('\n');
            return sb.ToString();
        }

        public static CrossLink Parse(string text)
        {
            var lines = (text ?? "").Replace("\r\n", "\n").Split('\n');
            if (lines.Length == 0 || !lines[0].StartsWith("ITTRADIB", StringComparison.Ordinal)) throw new FormatException("No es el vínculo de una matriz de transversales.");
            var l = new CrossLink();
            foreach (string raw in lines.Skip(1))
            {
                int i = raw.IndexOf('=');
                if (i <= 0) continue;
                string k = raw.Substring(0, i), v = raw.Substring(i + 1);
                var f = v.Split(';');
                switch (k)
                {
                    case "G": l.General.AddRange(v.Split(new[] { (char)44 }, StringSplitOptions.RemoveEmptyEntries)); break;
                    case "Title": l.Title = v; break;
                    case "Tra": l.TraPath = v; break;
                    case "Axis": l.AxisPath = v; break;
                    case "Origin": l.OriginX = double.Parse(f[0], Inv); l.OriginY = double.Parse(f[1], Inv); break;
                    case "Cell": l.CellLength = double.Parse(f[0], Inv); l.CellHeight = double.Parse(f[1], Inv); l.Scale = double.Parse(f[2], Inv); break;
                    case "Grid": l.Rows = int.Parse(f[0], Inv); l.Columns = int.Parse(f[1], Inv); l.Inverted = f[2] == "1"; break;
                    case "P":
                        var p = new CrossLinkProfile { Number = int.Parse(f[0], Inv), Pk = double.Parse(f[1], Inv), AxisX = double.Parse(f[2], Inv), AxisY = double.Parse(f[3], Inv), AxisZ = double.Parse(f[4], Inv), MinOffset = double.Parse(f[5], Inv), MaxOffset = double.Parse(f[6], Inv) };
                        if (f.Length > 7 && f[7].Length > 0) p.Handles.AddRange(f[7].Split(','));
                        l.Profiles.Add(p);
                        break;
                }
            }
            return l;
        }
    }
}
