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
            return doc;
        }

        /// <summary>Texto del .EJE del eje (formato de el programa de referencia).</summary>
        public static string ToText(PlanAxis axis) { return EjeFile.ToText(ToDocument(axis)); }

        /// <summary>Escribe el .EJE del eje (atómico; no sobrescribe salvo que se pida).</summary>
        public static void Write(PlanAxis axis, string path, bool overwrite) { EjeFile.Write(ToDocument(axis), path, overwrite); }

        /// <summary>
        /// Eje de un .EJE de rectas y arcos: cada nodo salvo el último inicia un elemento cuya longitud es la diferencia de PK con el siguiente.
        /// Los ficheros con clotoides se rechazan (llegan con la 006b); las alineaciones tipadas se ignoran con un aviso.
        /// </summary>
        /// <exception cref="ArgumentException">Menos de dos nodos, clotoides, PK que no avanzan.</exception>
        public static PlanAxis FromDocument(EjeDocument doc)
        {
            if (doc == null || doc.Elements.Count < 2) throw new ArgumentException("el eje necesita al menos dos nodos");
            for (int i = 0; i < doc.Elements.Count; i++)
                if (doc.Elements[i].ClothoidParameter != 0)
                    throw new ArgumentException("el nodo " + (i + 1) + " tiene una clotoide (parámetro A " + doc.Elements[i].ClothoidParameter.ToString("0.###", CultureInfo.InvariantCulture)
                        + "): los ejes con clotoides no se admiten todavía (spec 006b)");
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
                var e = n0.Radius == 0 ? AxisElement.NewLine(n0.Pk, n0.X, n0.Y, n0.Azimuth, len) : AxisElement.NewArc(n0.Pk, n0.X, n0.Y, n0.Azimuth, len, n0.Radius);
                axis.Elements.Add(e);
                double ex, ey; e.EndPoint(out ex, out ey);
                double d = Math.Sqrt((ex - n1.X) * (ex - n1.X) + (ey - n1.Y) * (ey - n1.Y));
                if (d > 0.01)
                    axis.Issues.Add(new AxisIssue { Vertex = i + 1, Pk = n1.Pk, X = n1.X, Y = n1.Y, Message = "el nodo " + (i + 2) + " no coincide con el final del elemento anterior (" + d.ToString("0.###", CultureInfo.InvariantCulture) + " m)" });
            }
            if (axis.Elements.Count == 0) throw new ArgumentException("el fichero no contiene ningún elemento con longitud");
            AxisBuilder.CheckTangents(axis);
            if (doc.Alignments.Count > 0)
                axis.Issues.Add(new AxisIssue { Message = "se ignoran " + doc.Alignments.Count + " alineaciones del fichero (alineaciones tipadas: spec 006d)" });
            return axis;
        }

        /// <summary>Lee un .EJE como eje.</summary>
        public static PlanAxis Read(string path) { return FromDocument(EjeFile.Read(path)); }
    }
}
