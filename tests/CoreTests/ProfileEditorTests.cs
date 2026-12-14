using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas del modelo de edición del «Editor de transversales» (spec 037b, RF-12 a RF-15).</summary>
    static partial class Program
    {
        /// <summary>Tres cortes (PK 10, 20 y 30) de cinco vértices: −6, −2, 0 (eje), 3 y 6.</summary>
        static TraDocument EditDoc()
        {
            var d = new TraDocument();
            for (int i = 0; i < 3; i++)
            {
                var p = new TraProfile { Pk = 10 * (i + 1) };
                foreach (var q in new[] { new[] { -6.0, 100.0 }, new[] { -2.0, 101 }, new[] { 0.0, 100.5 }, new[] { 3.0, 102 }, new[] { 6.0, 101.5 } })
                    p.Points.Add(new TraPoint { Offset = q[0], Elevation = q[1] + i * 0.1, Layer = "REF" });
                d.Profiles.Add(p);
            }
            return d;
        }

        static string Offs(TraProfile p) { return string.Join(" ", p.Points.Select(t => t.Offset.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture))); }

        /// <summary>T9.1 (RF-12): navegación y operaciones del modelo.</summary>
        static void TestEditModelOps()
        {
            var m = new ProfileEditModel(EditDoc());
            Check(m.ProfileCount == 3 && m.ProfileIndex == 0 && m.Pk == 10 && !m.Modified && !m.CanUndo && !m.CanRedo, "estado inicial");
            Check(m.Next() && m.Pk == 20 && m.Last() && m.Pk == 30 && !m.Next() && m.Previous() && m.Pk == 20 && m.First() && m.Pk == 10 && !m.Previous(), "navegación");
            Check(m.GoToPk(30) && m.ProfileIndex == 2 && !m.GoToPk(25) && m.ProfileIndex == 2 && m.GoToIndex(1) && !m.GoToIndex(3) && !m.GoToIndex(-1), "ir a un PK o a un índice");
            Check(m.Pks.SequenceEqual(new[] { 10.0, 20, 30 }), "lista de PK");
            m.First();

            // Mover
            var r = m.MoveVertex(1, -2.5, 101.2);
            Check(r.Ok && m.Current.Points[1].Offset == -2.5 && m.Current.Points[1].Elevation == 101.2 && m.Modified && m.CanUndo, "mover un vértice");
            r = m.MoveVertex(0, -1, 100);
            Check(r.Ok && Math.Abs(m.Current.Points[0].Offset - (-2.5 - ProfileEditModel.MinGap)) < 1e-12 && r.Message.Length > 0, "mover más allá del vecino lo acota a 1 mm: " + m.Current.Points[0].Offset);
            r = m.MoveVertex(2, 1, 100.7);
            Check(r.Ok && m.Current.Points[2].Offset == 0 && m.Current.Points[2].Elevation == 100.7 && r.Message.Contains("eje"), "el vértice del eje solo cambia de cota");
            Check(!m.MoveVertex(9, 0, 0).Ok && !m.MoveVertex(-1, 0, 0).Ok, "índice fuera de rango");
            Check(!m.MoveVertex(1, double.NaN, 0).Ok, "valor no finito");

            // Código
            Check(m.SetCode(3, "TALUD").Ok && m.Current.Points[3].Layer == "TALUD" && !m.SetCode(7, "X").Ok, "cambiar el código");

            // Insertar
            m = new ProfileEditModel(EditDoc());
            r = m.InsertVertex(1.5, 101.0);
            Check(r.Ok && Offs(m.Current) == "-6 -2 0 1.5 3 6" && r.Index == 3 && m.Current.Points[3].Layer == "REF", "insertar ordenado con el código del vecino anterior: " + Offs(m.Current));
            Check(m.InsertVertex(-7, 99, "ZZ").Ok && m.Current.Points[0].Offset == -7 && m.Current.Points[0].Layer == "ZZ", "insertar al principio con código propio");
            Check(!m.InsertVertex(1.5004, 100).Ok && !m.InsertVertex(0, 100).Ok && !m.InsertVertex(double.PositiveInfinity, 0).Ok, "no se admiten dos cotas a la misma distancia");

            // Eliminar
            m = new ProfileEditModel(EditDoc());
            Check(m.DeleteVertex(1).Ok && Offs(m.Current) == "-6 0 3 6", "eliminar un vértice");
            r = m.DeleteVertex(1);
            Check(!r.Ok && r.Message.Contains("eje") && m.Current.Points.Count == 4, "el vértice del eje no se elimina");
            m = new ProfileEditModel(EditDoc());
            r = m.DeleteRange(0, 3);
            Check(r.Ok && r.Count == 3 && Offs(m.Current) == "0 6", "un rango conserva el vértice del eje: " + Offs(m.Current));
            m = new ProfileEditModel(EditDoc());
            r = m.DeleteRange(3, 1);
            Check(r.Ok && r.Count == 2 && Offs(m.Current) == "-6 0 6", "rango dado al revés: " + Offs(m.Current));
            m = new ProfileEditModel(EditDoc());
            r = m.DeleteInWindow(-7, -1, 99, 102);
            Check(r.Ok && r.Count == 2 && Offs(m.Current) == "0 3 6", "ventana: " + Offs(m.Current));
            Check(!m.DeleteInWindow(100, 200, 0, 1).Ok, "ventana sin vértices");
            m = new ProfileEditModel(EditDoc());
            m.Select(new[] { 0, 3, 7 });
            Check(m.Selection.SequenceEqual(new[] { 0, 3 }), "la selección descarta índices inexistentes");
            r = m.DeleteSelected();
            Check(r.Ok && r.Count == 2 && Offs(m.Current) == "-2 0 6" && m.Selection.Count == 0, "eliminar la selección: " + Offs(m.Current));

            // Dibujar (sustituir o crear un corte)
            m = new ProfileEditModel(EditDoc());
            var pts = new List<TraPoint> { new TraPoint { Offset = 4, Elevation = 100 }, new TraPoint { Offset = -4, Elevation = 100.2, Layer = "X" }, new TraPoint { Offset = 0, Elevation = 100.1 } };
            r = m.ReplaceProfile(25, pts);
            Check(r.Ok && m.ProfileCount == 4 && m.Pks.SequenceEqual(new[] { 10.0, 20, 25, 30 }) && m.Pk == 25 && Offs(m.Current) == "-4 0 4" && m.Current.Points[0].Layer == "X" && m.Current.Points[1].Layer == "REF", "crear un corte en un PK nuevo (ordenado; código por defecto REF)");
            r = m.ReplaceProfile(20, pts);
            Check(r.Ok && m.ProfileCount == 4 && m.Pk == 20 && Offs(m.Current) == "-4 0 4", "sustituir el corte de un PK existente");
            Check(!m.ReplaceProfile(40, new List<TraPoint> { new TraPoint { Offset = 1, Elevation = 1 }, new TraPoint { Offset = 1.0003, Elevation = 2 } }).Ok && m.ProfileCount == 4, "dos vértices a la misma distancia");
            Check(!m.ReplaceProfile(40, new List<TraPoint>()).Ok, "sin vértices");
            r = m.ReplaceProfile(26, new List<TraPoint> { new TraPoint { Offset = -3, Elevation = 100 }, new TraPoint { Offset = 5, Elevation = 102 } });
            Check(r.Ok && Offs(m.Current) == "-3 0 5" && Math.Abs(m.Current.Points[1].Elevation - 100.75) < 1e-9 && m.Current.Points[1].Layer == "REF" && m.IsAxisVertex(1), "una polilínea que cruza el eje recibe un vértice de eje interpolado: " + Offs(m.Current));
            r = m.ReplaceProfile(27, new List<TraPoint> { new TraPoint { Offset = 2, Elevation = 100 }, new TraPoint { Offset = 5, Elevation = 102 } });
            Check(r.Ok && Offs(m.Current) == "2 5", "una polilínea que no cruza el eje no recibe vértice de eje");

            // Fusionar
            m = new ProfileEditModel(EditDoc());
            r = m.MergePoints(new List<TraPoint> { new TraPoint { Offset = 1, Elevation = 100.9 }, new TraPoint { Offset = 2, Elevation = 100.95 } }, false);
            Check(r.Ok && Offs(m.Current) == "-6 -2 0 1 2 3 6", "fusión rápida: unión: " + Offs(m.Current));
            m = new ProfileEditModel(EditDoc());
            r = m.MergePoints(new List<TraPoint> { new TraPoint { Offset = -3, Elevation = 100.5 }, new TraPoint { Offset = 1, Elevation = 101.0 } }, true);
            Check(r.Ok && Offs(m.Current) == "-6 -3 0 1 3 6", "fusión: la nueva polilínea sustituye lo que hay en su rango salvo el vértice del eje: " + Offs(m.Current));
            m = new ProfileEditModel(EditDoc());
            r = m.MergePoints(new List<TraPoint> { new TraPoint { Offset = 3.0004, Elevation = 105 } }, false);
            Check(r.Ok && Offs(m.Current) == "-6 -2 0 3 6" && m.Current.Points[3].Offset == 3.0004 && m.Current.Points[3].Elevation == 105, "un punto a menos de 1 mm de un vértice lo sustituye: " + Offs(m.Current));

            // Eliminar el PK
            m = new ProfileEditModel(EditDoc());
            m.GoToPk(20);
            r = m.DeleteProfile();
            Check(r.Ok && m.ProfileCount == 2 && m.Pks.SequenceEqual(new[] { 10.0, 30 }) && m.Pk == 30, "eliminar el PK actual pasa al siguiente");
            m.DeleteProfile();
            Check(m.ProfileCount == 1 && m.Pk == 10, "eliminar el último PK pasa al anterior");
            Check(!m.DeleteProfile().Ok && m.ProfileCount == 1, "el último corte no se elimina");
        }

        /// <summary>T9.1 (RF-12): reglas del manual y vértices extremos.</summary>
        static void TestEditModelRules()
        {
            var m = new ProfileEditModel(EditDoc());
            Check(m.IsAxisVertex(2) && !m.IsAxisVertex(1) && !m.IsAxisVertex(9), "vértice del eje");
            // sin vértice de eje: cualquier vértice se puede mover y eliminar
            var d = new TraDocument(); var p = new TraProfile { Pk = 5 };
            p.Points.Add(new TraPoint { Offset = -3, Elevation = 10 }); p.Points.Add(new TraPoint { Offset = 4, Elevation = 11 });
            d.Profiles.Add(p);
            m = new ProfileEditModel(d);
            Check(!m.IsAxisVertex(0) && m.MoveVertex(1, 1, 12).Ok && m.DeleteVertex(0).Ok, "sin vértice de eje");
            Check(!m.DeleteVertex(0).Ok && m.Current.Points.Count == 1, "no se puede dejar un corte sin vértices");
            // el modelo trabaja sobre una copia
            var src = EditDoc();
            var mm = new ProfileEditModel(src);
            mm.MoveVertex(0, -5, 99);
            Check(src.Profiles[0].Points[0].Offset == -6, "el documento original no cambia");
            // Un vértice movido puede quedar a 1 mm del vecino pero nunca menos
            var r = mm.MoveVertex(1, -5.0005, 101);
            Check(r.Ok && mm.Current.Points[1].Offset - mm.Current.Points[0].Offset >= ProfileEditModel.MinGap - 1e-12, "al menos 1 mm entre vecinos");
            Check(!new ProfileEditModel(new TraDocument()).GoToIndex(0), "documento vacío");
        }

        /// <summary>T9.3 (RF-15): guardar sin editar deja el fichero idéntico; con una edición solo cambia ese vértice, como el editor de el programa de referencia (editor_a.TRA).</summary>
        static void TestEditorSaveOracle()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(T037("Solera.TRA")) || !File.Exists(T037("editor_a.TRA"))) return;
                string dir = Path.Combine(Path.GetTempPath(), "itt_edsave_" + Guid.NewGuid().ToString("N").Substring(0, 6));
                Directory.CreateDirectory(dir);
                try
                {
                    string orig = T037("Solera.TRA"), copy = Path.Combine(dir, "Solera.TRA");
                    File.Copy(orig, copy);
                    var m = new ProfileEditModel(TraFile.Read(copy));
                    string bak = m.Save(copy, true);
                    Check(File.ReadAllBytes(copy).SequenceEqual(File.ReadAllBytes(orig)), "guardar sin editar deja el fichero idéntico");
                    Check(bak != null && File.Exists(bak) && File.ReadAllBytes(bak).SequenceEqual(File.ReadAllBytes(orig)), "copia .BAK del original");
                    Check(!m.Modified, "sin cambios no está modificado");

                    // La edición de el programa de referencia: PK 10, vértice 2 (distancia −3,660), cota 1234,114 → 1234,200
                    Check(m.GoToPk(10) && m.Current.Points[1].Offset == -3.660, "el vértice del oráculo: " + m.Current.Points[1].Offset);
                    Check(m.MoveVertex(1, -3.660, 1234.200).Ok && m.Modified, "mover la cota");
                    string saved = Path.Combine(dir, "editado.TRA");
                    m.Save(saved, false);
                    Check(!m.Modified, "tras guardar no está modificado");
                    var got = TraFile.Read(saved); var want = TraFile.Read(T037("editor_a.TRA"));
                    Check(got.HeaderLines.SequenceEqual(want.HeaderLines), "cabecera conservada");
                    string d = DiffTra(got, want, 0.0006);
                    Check(d == null, "numéricamente igual al fichero que guardó el editor de el programa de referencia: " + d);
                    var o = TraFile.Read(orig);
                    int diff = 0;
                    for (int i = 0; i < o.Profiles.Count; i++)
                        for (int k = 0; k < o.Profiles[i].Points.Count; k++)
                            if (o.Profiles[i].Points[k].Elevation != got.Profiles[i].Points[k].Elevation || o.Profiles[i].Points[k].Offset != got.Profiles[i].Points[k].Offset) diff++;
                    Check(diff == 1, "solo cambia un vértice: " + diff);
                    // deshacer y guardar devuelve el original
                    m.Undo(); string back = Path.Combine(dir, "vuelta.TRA"); m.Save(back, false);
                    Check(File.ReadAllBytes(back).SequenceEqual(File.ReadAllBytes(orig)), "deshacer y guardar deja el original");
                }
                finally { try { Directory.Delete(dir, true); } catch { } }
            });
        }

        static bool EditDocValid(TraDocument d)
        {
            double lastPk = double.NegativeInfinity;
            foreach (var p in d.Profiles)
            {
                if (p.Pk < lastPk) return false;
                lastPk = p.Pk;
                if (p.Points.Count == 0) return false;
                for (int i = 1; i < p.Points.Count; i++)
                    if (p.Points[i].Offset - p.Points[i - 1].Offset < ProfileEditModel.MinGap - 1e-9) return false;
            }
            return true;
        }

        /// <summary>T9.1 (RF-12): deshacer y rehacer, con 200 operaciones aleatorias que mantienen el documento válido.</summary>
        static void TestEditModelUndo()
        {
            var m = new ProfileEditModel(EditDoc());
            m.MoveVertex(1, -2.5, 101.2);
            Check(m.CanUndo && !m.CanRedo, "tras editar se puede deshacer");
            var u = m.Undo();
            Check(u.Ok && m.Current.Points[1].Offset == -2 && m.Current.Points[1].Elevation == 101 && !m.CanUndo && m.CanRedo && !m.Modified, "deshacer devuelve el vértice y el documento queda sin modificar");
            var re = m.Redo();
            Check(re.Ok && m.Current.Points[1].Offset == -2.5 && m.CanUndo && !m.CanRedo && m.Modified, "rehacer");
            Check(!m.Redo().Ok && !new ProfileEditModel(EditDoc()).Undo().Ok, "sin nada que rehacer o deshacer");
            // una operación nueva borra la pila de rehacer
            m.Undo(); m.DeleteVertex(0);
            Check(!m.CanRedo, "una edición nueva descarta lo rehecho");
            // eliminar un PK y crear otro se deshacen
            m = new ProfileEditModel(EditDoc()); string t0 = TraFile.ToText(m.Document);
            m.GoToPk(20); m.DeleteProfile();
            m.ReplaceProfile(15, new List<TraPoint> { new TraPoint { Offset = -1, Elevation = 1 }, new TraPoint { Offset = 1, Elevation = 2 } });
            Check(m.Undo().Ok && m.Undo().Ok && TraFile.ToText(m.Document) == t0, "deshacer crear y eliminar un PK devuelve el documento");

            // Propiedad: 200 operaciones aleatorias
            var rnd = new Random(37);
            m = new ProfileEditModel(EditDoc());
            string original = TraFile.ToText(m.Document);
            int done = 0;
            for (int n = 0; n < 200; n++)
            {
                int k = rnd.Next(10);
                var cur = m.Current;
                ProfileEditResult r = null;
                switch (k)
                {
                    case 0: r = m.MoveVertex(rnd.Next(cur.Points.Count), rnd.NextDouble() * 14 - 7, 99 + rnd.NextDouble() * 4); break;
                    case 1: r = m.InsertVertex(rnd.NextDouble() * 14 - 7, 99 + rnd.NextDouble() * 4); break;
                    case 2: r = m.DeleteVertex(rnd.Next(cur.Points.Count)); break;
                    case 3: { int a = rnd.Next(cur.Points.Count), b = rnd.Next(cur.Points.Count); r = m.DeleteRange(a, b); break; }
                    case 4: r = m.SetCode(rnd.Next(cur.Points.Count), "C" + rnd.Next(5)); break;
                    case 5: r = m.DeleteInWindow(rnd.NextDouble() * 6 - 7, rnd.NextDouble() * 6 + 1, 99, 103); break;
                    case 6: r = m.ReplaceProfile(5 * rnd.Next(1, 9), new List<TraPoint> { new TraPoint { Offset = -3 + rnd.NextDouble(), Elevation = 100 }, new TraPoint { Offset = rnd.NextDouble() + 1, Elevation = 101 } }); break;
                    case 7: r = m.MergePoints(new List<TraPoint> { new TraPoint { Offset = rnd.NextDouble() * 12 - 6, Elevation = 100.5 } }, rnd.Next(2) == 0); break;
                    case 8: r = m.DeleteProfile(); break;
                    default: m.GoToIndex(rnd.Next(m.ProfileCount)); break;
                }
                if (r != null && r.Ok && r.Count > 0) done++;
                Check(EditDocValid(m.Document), "tras la operación " + n + " (tipo " + k + ") el documento es válido");
            }
            Check(done > 60, "se hicieron operaciones: " + done);
            string after = TraFile.ToText(m.Document);
            int undone = 0; while (m.CanUndo) { Check(m.Undo().Ok, "deshacer " + undone); undone++; Check(EditDocValid(m.Document), "válido tras deshacer " + undone); }
            Check(undone == done, "tantos deshacer como operaciones hechas: " + undone + " frente a " + done);
            Check(TraFile.ToText(m.Document) == original && !m.Modified, "deshacer todo devuelve el documento original");
            int redone = 0; while (m.CanRedo) { Check(m.Redo().Ok, "rehacer " + redone); redone++; }
            Check(redone == done && TraFile.ToText(m.Document) == after, "rehacer todo devuelve el estado final");
        }
    }
}
