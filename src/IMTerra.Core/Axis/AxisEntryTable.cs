using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Fila de <see cref="AxisEntryTable"/>: un nodo del eje con los datos del elemento que empieza en él.</summary>
    public sealed class EntryRow
    {
        public double Pk, X, Y, Azimuth;
        /// <summary>Radio con signo (0 = recta; + a derechas) y parámetro A del elemento que empieza en el nodo (0 si no es clotoide).</summary>
        public double Radius, Parameter;
        /// <summary>Longitud del elemento que empieza en el nodo (0 en el nodo final).</summary>
        public double Length;
    }

    /// <summary>
    /// «Entrada de Eje…» de el programa de referencia (spec 060, RF-3; §76.3): el eje como lista de nodos que se rellenan a mano. Al dar los datos de un nodo
    /// (radio, parámetro y longitud) se calcula el nodo siguiente, que sigue siendo el final del tramo; una clotoide es de entrada (curvatura 0 →
    /// 1/R) con L = A²/R. El PK, la X y la Y del primer nodo y su azimut se dan; el azimut de otro nodo solo se edita si el tramo anterior es recto.
    /// </summary>
    public sealed class AxisEntryTable
    {
        public readonly List<EntryRow> Rows = new List<EntryRow>();
        public double Speed = 80;
        public string Category = "Generica";

        public AxisEntryTable() { Rows.Add(new EntryRow()); }

        /// <summary>La tabla de unos nodos de .EJE (el radio, el parámetro y la longitud de cada elemento salen del nodo y del PK del siguiente).</summary>
        public static AxisEntryTable FromNodes(IList<EjeElement> nodes, double speed, string category)
        {
            if (nodes == null || nodes.Count < 2) throw new ArgumentException("el eje necesita al menos dos nodos");
            var t = new AxisEntryTable { Speed = speed, Category = category };
            t.Rows.Clear();
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i]; bool last = i == nodes.Count - 1;
                t.Rows.Add(new EntryRow { Pk = n.Pk, X = n.X, Y = n.Y, Azimuth = n.Azimuth, Radius = last ? 0 : n.Radius, Parameter = last ? 0 : n.ClothoidParameter, Length = last ? 0 : nodes[i + 1].Pk - n.Pk });
            }
            return t;
        }

        /// <summary>Datos del primer nodo.</summary>
        public void SetStart(double x, double y, double azimuthGon, double pk)
        {
            var r = Rows[0]; r.X = x; r.Y = y; r.Azimuth = AxisMath.NormGon(azimuthGon); r.Pk = pk;
            Recalculate(0);
        }

        /// <summary>
        /// Radio, parámetro y longitud del elemento que empieza en el nodo <paramref name="i"/>. Con parámetro, la longitud se calcula (A²/R) y se
        /// ignora la dada; en el último nodo se añade el nodo final.
        /// </summary>
        /// <exception cref="ArgumentException">Clotoide sin radio, longitud no positiva o datos no finitos.</exception>
        public void SetData(int i, double radius, double parameter, double length)
        {
            if (i < 0 || i >= Rows.Count) throw new ArgumentException("el nodo " + (i + 1) + " no existe");
            if (double.IsNaN(radius) || double.IsInfinity(radius) || double.IsNaN(parameter) || parameter < 0 || double.IsInfinity(parameter)) throw new ArgumentException("datos no válidos");
            if (parameter > 0)
            {
                // de entrada (radio dado): L = A²/R, como el programa de referencia (§76.3); de salida (radio 0): empieza con el radio de la curva anterior
                double rr = radius != 0 ? radius : StartRadius(i);
                if (rr == 0) throw new ArgumentException("La clotoide necesita un radio distinto de 0 (o una curva anterior de la que tomar el radio)");
                length = parameter * parameter / Math.Abs(rr);
            }
            else if (double.IsNaN(length) || double.IsInfinity(length) || length <= 0) throw new ArgumentException("La longitud debe ser positiva");
            var r = Rows[i]; r.Radius = radius; r.Parameter = parameter; r.Length = length;
            if (i == Rows.Count - 1) Rows.Add(new EntryRow());
            Recalculate(i);
        }

        /// <summary>Azimut de un nodo: solo el primero o el que sigue a una recta.</summary>
        public void SetAzimuth(int i, double azimuthGon)
        {
            if (i < 0 || i >= Rows.Count) throw new ArgumentException("el nodo " + (i + 1) + " no existe");
            if (i > 0 && (Rows[i - 1].Radius != 0 || Rows[i - 1].Parameter > 0)) throw new ArgumentException("El azimut no se puede editar tras una curva o una clotoide");
            Rows[i].Azimuth = AxisMath.NormGon(azimuthGon);
            Recalculate(i);
        }

        /// <summary>
        /// PK de un nodo: el del primero se da; el de otro acorta o alarga el elemento anterior (solo si es una recta o un arco).
        /// </summary>
        /// <exception cref="ArgumentException">«ERROR: P.K. repetido» o PK que no avanza.</exception>
        public void SetPk(int i, double pk)
        {
            if (i < 0 || i >= Rows.Count) throw new ArgumentException("el nodo " + (i + 1) + " no existe");
            for (int k = 0; k < Rows.Count; k++)
                if (k != i && Math.Abs(Rows[k].Pk - pk) < 1e-9) throw new ArgumentException("ERROR: P.K. repetido");
            if (i == 0) { Rows[0].Pk = pk; Recalculate(0); return; }
            var prev = Rows[i - 1];
            if (prev.Parameter > 0 || pk - prev.Pk <= 0) throw new ArgumentException("el PK del nodo " + (i + 1) + " no puede ser " + pk.ToString("0.###", CultureInfo.InvariantCulture));
            prev.Length = pk - prev.Pk;
            Recalculate(i - 1);
        }

        /// <summary>*Borrar*: suprime el nodo y recalcula el eje con los restantes.</summary>
        public void Delete(int i)
        {
            if (i < 0 || i >= Rows.Count - 1 || Rows.Count < 3) return;
            Rows.RemoveAt(i);
            Recalculate(Math.Max(0, i - 1));
        }

        /// <summary>
        /// *Insertar* (spec 062c, RF-6, P-5): añade un tramo al final del eje, con el radio, el parámetro y la longitud dados (como <see cref="SetData"/> en
        /// el nodo final, que pasa a ser el inicio del tramo nuevo).
        /// </summary>
        public void Append(double radius, double parameter, double length) { SetData(Rows.Count - 1, radius, parameter, length); }

        /// <summary>*Desplazar P.K.* (spec 062c, RF-6): el eje empieza en <paramref name="startPk"/> y todos los PK se desplazan igual (<see cref="AxisEdit.ShiftPk"/>).</summary>
        public void ShiftPk(double startPk)
        {
            if (double.IsNaN(startPk) || double.IsInfinity(startPk)) throw new ArgumentException("PK no válido");
            double d = startPk - Rows[0].Pk;
            foreach (var r in Rows) r.Pk += d;
        }

        /// <summary>*Invertir* (spec 062c, RF-6): el eje recorrido al revés con el mismo PK inicial (<see cref="AxisEdit.Reverse"/>).</summary>
        /// <exception cref="ArgumentException">La tabla no forma un eje.</exception>
        public void Reverse()
        {
            var rev = AxisEdit.Reverse(ToAxis(null));
            var t = FromNodes(rev.ToNodes(), Speed, Category);
            Rows.Clear(); Rows.AddRange(t.Rows);
        }

        /// <summary>Recalcula los nodos desde el siguiente al <paramref name="from"/>.</summary>
        void Recalculate(int from)
        {
            for (int k = from; k + 1 < Rows.Count; k++)
            {
                var r = Rows[k];
                if (r.Length <= 0) continue;
                var e = Element(k);
                double x, y; e.EndPoint(out x, out y);
                var n = Rows[k + 1];
                n.X = x; n.Y = y; n.Azimuth = e.EndAzimuth; n.Pk = r.Pk + r.Length;
            }
        }

        /// <summary>Radio con el que acaba el elemento anterior al nodo <paramref name="i"/> (0 si es recta o el primero): el de inicio de una clotoide.</summary>
        double StartRadius(int i) { return i <= 0 ? 0 : Rows[i - 1].Radius; }

        AxisElement Element(int i)
        {
            var r = Rows[i];
            if (r.Parameter > 0)
            {
                if (r.Radius != 0) return AxisElement.NewClothoid(r.Pk, r.X, r.Y, r.Azimuth, r.Length, r.Parameter, r.Radius, true);
                return AxisElement.NewClothoid(r.Pk, r.X, r.Y, r.Azimuth, r.Length, r.Parameter, StartRadius(i), false, 0);
            }
            return r.Radius == 0 ? AxisElement.NewLine(r.Pk, r.X, r.Y, r.Azimuth, r.Length) : AxisElement.NewArc(r.Pk, r.X, r.Y, r.Azimuth, r.Length, r.Radius);
        }

        /// <summary>Los nodos como los del .EJE (el último con radio 0, D-9).</summary>
        public List<EjeElement> Nodes()
        {
            var l = new List<EjeElement>();
            for (int i = 0; i < Rows.Count; i++)
            {
                var r = Rows[i]; bool last = i == Rows.Count - 1;
                l.Add(new EjeElement { Pk = r.Pk, X = r.X, Y = r.Y, Azimuth = r.Azimuth, ClothoidParameter = last ? 0 : r.Parameter, Radius = last ? 0 : r.Radius });
            }
            return l;
        }

        /// <summary>El eje de la tabla.</summary>
        /// <exception cref="ArgumentException">Menos de dos nodos o una clotoide que no encaja con su curva anterior.</exception>
        public PlanAxis ToAxis(string name)
        {
            var doc = new EjeDocument { HasHeader = true, Speed = Speed, Norm = string.IsNullOrWhiteSpace(Category) ? AxisEje.DefaultCategory : string.Join("_", Category.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)), Extra = "0" };
            doc.Elements.AddRange(Nodes());
            var axis = AxisEje.FromDocument(doc);
            if (!string.IsNullOrEmpty(name)) axis.Name = name;
            axis.Category = Category; axis.Speed = Speed;
            return axis;
        }
    }
}
