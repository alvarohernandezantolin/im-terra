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
            foreach (var e in Elements)
                nodes.Add(new EjeElement
                {
                    Pk = e.Pk, X = e.X, Y = e.Y, Azimuth = e.Azimuth,
                    ClothoidParameter = e.Kind == AxisKind.Clothoid ? e.ClothoidA : 0,
                    Radius = e.Kind == AxisKind.Clothoid && !e.Entering ? 0 : e.Radius // la clotoide de salida lleva radio 0 (el del arco anterior)
                });
            if (Elements.Count > 0)
            {
                var last = Elements[Elements.Count - 1];
                double x, y; last.EndPoint(out x, out y);
                nodes.Add(new EjeElement { Pk = last.EndPk, X = x, Y = y, Azimuth = last.EndAzimuth, Radius = 0 });
            }
            return nodes;
        }

        public PlanAxis Clone()
        {
            var c = new PlanAxis { Name = Name, Category = Category, Speed = Speed };
            foreach (var e in Elements) c.Elements.Add(new AxisElement { Kind = e.Kind, Pk = e.Pk, X = e.X, Y = e.Y, Azimuth = e.Azimuth, Length = e.Length, Radius = e.Radius, ClothoidA = e.ClothoidA, Entering = e.Entering });
            foreach (var a in Alignments) c.Alignments.Add(a.Clone());
            foreach (var i in Issues) c.Issues.Add(new AxisIssue { Vertex = i.Vertex, Pk = i.Pk, X = i.X, Y = i.Y, Message = i.Message });
            return c;
        }
    }
}
