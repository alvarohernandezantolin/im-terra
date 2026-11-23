using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>T5 (RF-8): .TRA ida y vuelta, líneas por código y superficie de proyecto (recta y curva).</summary>
        static void TestSectionOutput()
        {
            foreach (bool curve in new[] { false, true })
            {
                var axis = curve ? AxisFrom(new[] { 0.0, 200, 200 }, new[] { 0.0, 0, 200 }, new[] { 0.0, 100, 0 }) : AxisFrom(new[] { 0.0, 300 }, new[] { 0.0, 0 }, null);
                var grade = new GradeLine();
                grade.Vertices.Add(new GradeVertex { Pk = 0, Elevation = 100 });
                grade.Vertices.Add(new GradeVertex { Pk = axis.EndPk, Elevation = 100 });
                double[] xs = { -300, 600, 600, -300 }, ys = { -300, -300, 400, 400 };
                var tin = new Tin(xs, ys, new[] { 95.0, 95, 95, 95 }, new[] { 0, 1, 2, 0, 2, 3 });
                var pks = SectionPks.Build(axis, 10);
                var secs = SectionProject.SolveAll(axis, grade, tin, new SectionParameters(), TypicalSection.Solera(), pks, false, null);
                string name = curve ? "curva" : "recta";
                string tmp = Path.Combine(Path.GetTempPath(), "sec007_" + Guid.NewGuid().ToString("N") + ".TRA");
                try
                {
                    SectionTra.Write(secs, tmp, null, null, false);
                    var back = SectionTra.FromDocument(TraFile.Read(tmp));
                    bool same = back.Count == secs.Count;
                    for (int i = 0; same && i < back.Count; i++)
                    {
                        same = back[i].Points.Count == secs[i].Points.Count && Near(back[i].Pk, secs[i].Pk, 5e-4);
                        for (int k = 0; same && k < back[i].Points.Count; k++)
                            same = Near(back[i].Points[k].Offset, secs[i].Points[k].Offset, 5e-4) && Near(back[i].Points[k].Elevation, secs[i].Points[k].Elevation, 5e-4) && back[i].Points[k].Code == secs[i].Points[k].Code;
                    }
                    Check(same, name + ": .TRA de ida y vuelta idéntico a 0,5 mm");
                }
                finally { try { File.Delete(tmp); } catch { } }
                var lines = SectionPlan.Lines(axis, secs);
                var eje = lines.First(l => l.Code == "0");
                Check(eje.Points.Count == secs.Count, name + ": línea del eje con un punto por PK");
                Check(lines.Any(l => l.Code == "119" && l.Side == "I") && lines.Any(l => l.Code == "119" && l.Side == "D"), name + ": líneas de pie de talud a cada lado");
                Check(eje.Points.All(p => Near(p.Z, 100, 1e-9)), name + ": el eje va a la cota de rasante");
                var surf = SectionSurface.Build(axis, secs);
                Check(surf.T.Length / 3 >= (secs.Count - 1) * 8, name + ": " + surf.T.Length / 3 + " triángulos");
                var mid = AxisQuery.PointAt(axis, 55);
                var q = SectionPlan.Place(mid, 1.0, 0);
                double z;
                bool ok = surf.TryGetZ(q.X, q.Y, out z);
                Check(ok && Math.Abs(z - (100 - 0.02)) < 5e-3, name + ": la superficie pasa por el carril (z " + z.ToString("0.000", CultureInfo.InvariantCulture) + ")");
            }
        }
    }
}
