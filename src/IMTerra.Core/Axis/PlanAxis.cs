using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Eje en planta de rectas y arcos con su PK inicial y los datos de la cabecera del .EJE (spec 006a).</summary>
    public sealed class PlanAxis
    {
        public string Name = "Eje1";
        /// <summary>Texto de la categoría que va a la cabecera del .EJE (el programa de referencia escribe «Generica»).</summary>
        public string Category = "Generica";
        /// <summary>Velocidad de proyecto (km/h).</summary>
        public double Speed = 80;
        public readonly List<AxisElement> Elements = new List<AxisElement>();
        public readonly List<AxisIssue> Issues = new List<AxisIssue>();
        /// <summary>Alineaciones tipadas que definen el eje (vacío si viene de elementos sueltos; spec 006d).</summary>
        public readonly List<AxisAlignment> Alignments = new List<AxisAlignment>();

        public double StartPk { get { return Elements.Count == 0 ? 0 : Elements[0].Pk; } }
        public double EndPk { get { return Elements.Count == 0 ? 0 : Elements[Elements.Count - 1].EndPk; } }
        public double Length { get { double s = 0; foreach (var e in Elements) s += e.Length; return s; } }

        /// <summary>Coordenadas del final del eje.</summary>
        public void EndPoint(out double x, out double y)
        {
            if (Elements.Count == 0) { x = y = 0; return; }
            Elements[Elements.Count - 1].EndPoint(out x, out y);
        }

        /// <summary>
        /// Nodos del .EJE: uno por elemento (su inicio, con el radio del elemento) y uno final con el azimut final repetido y radio 0
        /// (observado en el programa de referencia, Funciones_probadas §31).
        /// </summary>
        public List<EjeElement> ToNodes()
        {
            var nodes = new List<EjeElement>();
            // un eje que empieza en una clotoide con curvatura finita (recortado dentro de ella) lleva antes un arco de 1 m con el radio de ese
            // punto, que da el radio inicial a la clotoide (el programa de referencia, §76.7)
            if (Elements.Count > 0 && Elements[0].Kind == AxisKind.Clothoid)
            {
                var c0 = Elements[0]; double r0 = c0.RadiusAt(0);
                if (r0 != 0)
                {
                    var stub = AxisElement.NewArc(c0.Pk, c0.X, c0.Y, c0.Azimuth, 1, r0);
                    double sx, sy, saz; stub.PointAt(-1, out sx, out sy, out saz);
                    nodes.Add(new EjeElement { Pk = c0.Pk - 1, X = sx, Y = sy, Azimuth = saz, ClothoidParameter = 0, Radius = r0 });
                }
            }
            foreach (var e in Elements)
            {
                nodes.Add(new EjeElement
                {
                    Pk = e.Pk, X = e.X, Y = e.Y, Azimuth = e.Azimuth,
                    ClothoidParameter = e.Kind == AxisKind.Clothoid ? e.ClothoidA : 0,
                    // la clotoide lleva el radio de su final (el programa de referencia, §31 y §73): la de entrada, el de la curva; la de salida, 0; la de
                    // entre dos radios, el del final (su radio inicial es el del elemento anterior)
                    Radius = e.Kind != AxisKind.Clothoid ? e.Radius : e.Entering ? e.Radius : e.Radius2
                });
                // un arco de más de 200 gon va en dos nodos iguales, como lo escribe el programa de referencia (spec 059, §75.3)
                if (e.Kind == AxisKind.Arc && e.Radius != 0 && e.Length / Math.Abs(e.Radius) > Math.PI)
                {
                    double x, y, az; e.PointAt(e.Length / 2, out x, out y, out az);
                    nodes.Add(new EjeElement { Pk = e.Pk + e.Length / 2, X = x, Y = y, Azimuth = az, Radius = e.Radius });
                }
            }
            if (Elements.Count > 0)
            {
                var last = Elements[Elements.Count - 1];
                double x, y; last.EndPoint(out x, out y);
                // una clotoide cortada por el final: el nodo final copia la A y el radio de la original (el programa de referencia, §76.7)
                nodes.Add(new EjeElement { Pk = last.EndPk, X = x, Y = y, Azimuth = last.EndAzimuth, ClothoidParameter = last.EndNodeA, Radius = last.EndNodeRadius });
            }
            return nodes;
        }

        public PlanAxis Clone()
        {
            var c = new PlanAxis { Name = Name, Category = Category, Speed = Speed };
            foreach (var e in Elements) c.Elements.Add(e.Clone());
            foreach (var a in Alignments) c.Alignments.Add(a.Clone());
            foreach (var i in Issues) c.Issues.Add(new AxisIssue { Vertex = i.Vertex, Pk = i.Pk, X = i.X, Y = i.Y, Message = i.Message });
            return c;
        }
    }
}
