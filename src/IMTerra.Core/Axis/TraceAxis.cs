using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Paso de un grupo de elementos de trazado a eje y de un eje a elementos (spec 057, RF-10; *Convertir a Eje* y *Desagrupar* un eje).</summary>
    public static class TraceAxis
    {
        /// <summary>
        /// El eje de los elementos encadenados, con el PK inicial, el nombre, la velocidad y la categoría. <paramref name="joints"/> es el informe
        /// de continuidad (las uniones que no cumplen, como los cuadros <c>comptan</c>/<c>compdis</c>), que va también a <see cref="PlanAxis.Issues"/>.
        /// </summary>
        public static PlanAxis ToAxis(IList<TraceElement> elements, string name, double startPk, double speed, string category, out List<TraceJoint> joints)
        {
            joints = TraceGroup.Continuity(elements);
            var axis = new PlanAxis { Name = string.IsNullOrWhiteSpace(name) ? "Eje1" : name, Speed = speed, Category = category ?? "" };
            double pk = startPk;
            foreach (var e in elements)
            {
                var c = e.Clone(); c.Pk = pk;
                axis.Elements.Add(c.ToAxisElement());
                pk += e.Length;
            }
            foreach (var j in joints) axis.Issues.Add(new AxisIssue { Pk = axis.Elements[j.Index].Pk, X = j.X, Y = j.Y, Message = j.Message });
            return axis;
        }

        /// <summary>Los elementos del eje como grupo, con sus PK.</summary>
        public static TraceGroup FromAxis(PlanAxis axis)
        {
            var g = new TraceGroup();
            foreach (var e in axis.Elements) g.Elements.Add(TraceElement.FromAxisElement(e));
            return g;
        }
    }
}
