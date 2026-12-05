using System;
using System.Globalization;
using System.IO;

namespace IMTerra.Core
{
    /// <summary>Conversión entre el eje en planta y el fichero .EJE de el programa de referencia (spec 006a, RF-7), solo rectas y arcos.</summary>
    public static class AxisEje
    {
        /// <summary>Nombre de la norma por defecto que escribe el programa de referencia con la categoría «Carretera general».</summary>
        public const string DefaultCategory = "Generica";

        /// <summary>
        /// Documento .EJE del eje: cabecera <c>* categoría velocidad 0</c>, un nodo por elemento y un último nodo con el azimut repetido.
        /// La categoría va en un solo campo de la cabecera: los espacios se sustituyen por «_» y, si está vacía, se usa «Generica».
        /// </summary>
        public static EjeDocument ToDocument(PlanAxis axis)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("el eje no tiene elementos");
            var doc = new EjeDocument { HasHeader = true, Speed = axis.Speed, Extra = "0" };
            string cat = (axis.Category ?? "").Trim();
            if (cat.Length == 0) cat = DefaultCategory;
            doc.Norm = string.Join("_", cat.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));
            doc.Elements.AddRange(axis.ToNodes());
            doc.Alignments.AddRange(AlignmentLines.ToLines(axis.Alignments));
            return doc;
        }

        /// <summary>Texto del .EJE del eje (formato de el programa de referencia).</summary>
        public static string ToText(PlanAxis axis) { return EjeFile.ToText(ToDocument(axis)); }

        /// <summary>Escribe el .EJE del eje (atómico; no sobrescribe salvo que se pida).</summary>
        public static void Write(PlanAxis axis, string path, bool overwrite) { EjeFile.Write(ToDocument(axis), path, overwrite); }

        /// <summary>
        /// Eje de un .EJE de rectas y arcos: cada nodo salvo el último inicia un elemento cuya longitud es la diferencia de PK con el siguiente.
        /// Admite clotoides de entrada (A y R), de salida (A y R = 0, con el radio de la curva anterior) y entre dos curvas del mismo sentido (A y el radio de su final; spec 057). Las alineaciones tipadas se ignoran con un aviso.
        /// </summary>
        /// <exception cref="ArgumentException">Menos de dos nodos, clotoides, PK que no avanzan.</exception>
        public static PlanAxis FromDocument(EjeDocument doc)
        {
            if (doc == null || doc.Elements.Count < 2) throw new ArgumentException("el eje necesita al menos dos nodos");
            var axis = new PlanAxis();
            if (doc.FileName != null) { string n = Path.GetFileNameWithoutExtension(doc.FileName); if (n.Length > 0) axis.Name = n; }
            if (doc.Norm != null) { axis.Category = doc.Norm; axis.Speed = doc.Speed; }
            for (int i = 0; i + 1 < doc.Elements.Count; i++)
            {
                var n0 = doc.Elements[i]; var n1 = doc.Elements[i + 1];
                double len = n1.Pk - n0.Pk;
                if (len <= 1e-9)
                {
                    axis.Issues.Add(new AxisIssue { Vertex = i, Pk = n0.Pk, X = n0.X, Y = n0.Y, Message = "nodo " + (i + 1) + ": el PK no avanza; se omite el elemento" });
                    continue;
                }
                AxisElement e = NodeElement(axis, doc, i, n0, len);
                axis.Elements.Add(e);
                double ex, ey; e.EndPoint(out ex, out ey);
                double d = Math.Sqrt((ex - n1.X) * (ex - n1.X) + (ey - n1.Y) * (ey - n1.Y));
                if (d > 0.001)
                    axis.Issues.Add(new AxisIssue { Vertex = i + 1, Pk = n1.Pk, X = n1.X, Y = n1.Y, Message = "el nodo " + (i + 2) + " no coincide con el final del elemento anterior (" + d.ToString("0.###", CultureInfo.InvariantCulture) + " m)" });
            }
            if (axis.Elements.Count == 0) throw new ArgumentException("el fichero no contiene ningún elemento con longitud");
            AxisBuilder.CheckTangents(axis);
            axis.Alignments.AddRange(AlignmentLines.Parse(doc.Alignments));
            int unknown = 0;
            foreach (var a in axis.Alignments) if (a.Kind == AlignmentKind.Unknown) unknown++;
            if (unknown > 0)
                axis.Issues.Add(new AxisIssue { Message = unknown + " alineaciones del fichero son de un tipo no soportado (se conservan sin interpretar y no se pueden recalcular)" });
            return axis;
        }

        /// <summary>
        /// Elemento que empieza en el nodo: recta, arco o clotoide. La clotoide lleva el radio de su final y empieza con el del elemento
        /// anterior (el programa de referencia, §31 y §73): de entrada si el anterior acaba en recta, de salida si su radio es 0 y, si los dos son finitos,
        /// entre dos radios (spec 057, P-1).
        /// </summary>
        static AxisElement NodeElement(PlanAxis axis, EjeDocument doc, int i, EjeElement n0, double len)
        {
            double a = Math.Abs(n0.ClothoidParameter);
            if (a == 0) return n0.Radius == 0 ? AxisElement.NewLine(n0.Pk, n0.X, n0.Y, n0.Azimuth, len) : AxisElement.NewArc(n0.Pk, n0.X, n0.Y, n0.Azimuth, len, n0.Radius);
            AxisElement prev = axis.Elements.Count > 0 ? axis.Elements[axis.Elements.Count - 1] : null;
            double r0 = prev == null ? 0 : prev.RadiusAt(prev.Length), r1 = n0.Radius;
            string nodo = "nodo " + (i + 1) + ": ";
            if (r0 == 0 && r1 == 0) throw new ArgumentException(nodo + "clotoide de salida sin curva anterior de la que tomar el radio");
            double k0 = r0 == 0 ? 0 : 1 / r0, k1 = r1 == 0 ? 0 : 1 / r1;
            if (r0 != 0 && r1 != 0 && Math.Sign(r0) != Math.Sign(r1))
                throw new ArgumentException(nodo + "clotoide entre dos curvas de sentido contrario (radios " + r0.ToString("0.###", CultureInfo.InvariantCulture) + " y " + r1.ToString("0.###", CultureInfo.InvariantCulture) + "): no se admite");
            if (r0 != 0 && r1 != 0 && Math.Abs(k1 - k0) < 1e-12)
                throw new ArgumentException(nodo + "clotoide entre dos curvas del mismo radio (" + r1.ToString("0.###", CultureInfo.InvariantCulture) + "): no tiene longitud posible");
            double expected = a * a * Math.Abs(k1 - k0);
            string formula = r0 == 0 || r1 == 0 ? "A²/R" : "A²·|1/R1 − 1/R0|";
            if (Math.Abs(expected - len) > 0.0005)
                axis.Issues.Add(new AxisIssue { Vertex = i, Pk = n0.Pk, X = n0.X, Y = n0.Y, Message = nodo + "la longitud de la clotoide (" + len.ToString("0.####", CultureInfo.InvariantCulture) + " m) no coincide con " + formula + " (" + expected.ToString("0.####", CultureInfo.InvariantCulture) + " m)" });
            bool entering = Math.Abs(k1) > Math.Abs(k0);
            return AxisElement.NewClothoid(n0.Pk, n0.X, n0.Y, n0.Azimuth, len, a, entering ? r1 : r0, entering, entering ? r0 : r1);
        }

        /// <summary>Lee un .EJE como eje.</summary>
        public static PlanAxis Read(string path) { return FromDocument(EjeFile.Read(path)); }
    }
}
