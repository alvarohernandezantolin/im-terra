using System;

namespace IMTerra.Core
{
    /// <summary>Conversión entre <see cref="GradeLine"/> y los ficheros .RAS (<see cref="RasDocument"/>) (spec 006c, RF-1).</summary>
    public static class GradeRas
    {
        /// <summary>Rasante de un .RAS: un vértice sin parámetro de acuerdo (0) no tiene acuerdo; la letra «C» es circular y el resto parabólico.</summary>
        public static GradeLine FromDocument(RasDocument doc)
        {
            var g = new GradeLine { Name = doc.FileName == null ? "" : System.IO.Path.GetFileNameWithoutExtension(doc.FileName) };
            foreach (var r in doc.Vertices)
            {
                var v = new GradeVertex(r.Pk, r.Elevation);
                if (r.Parameter != 0)
                {
                    v.Curve = r.Kind == "C" ? GradeCurve.Circular : GradeCurve.Parabolic;
                    v.Parameter = r.Parameter; v.Tangent = r.Tangent; v.Sag = r.Sag;
                    v.HasExit = r.HasExit; v.ExitParameter = r.ExitParameter; v.ExitTangent = r.ExitTangent;
                }
                g.Vertices.Add(v);
            }
            return g;
        }

        /// <summary>Documento .RAS de seis columnas (con rama de salida en los acuerdos asimétricos).</summary>
        public static RasDocument ToDocument(GradeLine line)
        {
            var d = new RasDocument { Layout = RasLayout.SixColumns };
            foreach (var v in line.Vertices)
            {
                var r = new RasVertex { Pk = v.Pk, Elevation = v.Elevation, Kind = v.Curve == GradeCurve.Circular ? "C" : "P" };
                if (v.Curve != GradeCurve.None)
                {
                    r.Parameter = v.Parameter; r.Tangent = v.Tangent; r.Sag = v.Sag;
                    r.HasExit = v.HasExit; r.ExitParameter = v.ExitParameter; r.ExitTangent = v.ExitTangent;
                }
                d.Vertices.Add(r);
            }
            return d;
        }
    }
}
