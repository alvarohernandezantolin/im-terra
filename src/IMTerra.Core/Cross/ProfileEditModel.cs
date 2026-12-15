using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Resultado de una operación del editor de perfiles: si se hizo, el motivo (o un aviso) y cuántos vértices afectó (spec 037b, RF-12).</summary>
    public sealed class ProfileEditResult
    {
        public bool Ok;
        public string Message = "";
        /// <summary>Índice del vértice afectado (o -1) y número de vértices cambiados.</summary>
        public int Index = -1, Count;

        internal static ProfileEditResult Fail(string message) { return new ProfileEditResult { Ok = false, Message = message }; }
        internal static ProfileEditResult Done(int index, int count, string message = "") { return new ProfileEditResult { Ok = true, Index = index, Count = count, Message = message }; }
    }

    /// <summary>
    /// Modelo de edición del «Editor de transversales» (spec 037b, RF-12; <c>Funciones_probadas.md</c> §48.3 y manual §3.33), sin CAD: un documento
    /// <see cref="TraDocument"/> (copia del dado), el corte actual, la selección de vértices y operaciones con las reglas del manual: en terreno no se admiten
    /// dos cotas a la misma distancia (mínimo <see cref="MinGap"/>), un vértice movido se queda entre sus vecinos y el vértice del eje se conserva (solo cambia
    /// de cota). Cada operación hecha entra en una pila de deshacer/rehacer que guarda el corte entero antes y después.
    /// </summary>
    public sealed class ProfileEditModel
    {
        /// <summary>Distancia mínima entre dos vértices de un corte (m): no se admiten dos cotas a la misma distancia (§3.33; se funden a menos de 1 mm).</summary>
        public const double MinGap = 0.001;
        const double PkTol = 5e-4;
        const string DefaultCode = RefProgram.Code;

        sealed class Entry
        {
            public double Pk;
            /// <summary>Vértices del corte antes y después; null = el corte no existía / no existe.</summary>
            public List<TraPoint> Before, After;
        }

        readonly TraDocument _doc;
        readonly List<Entry> _undo = new List<Entry>(), _redo = new List<Entry>();
        readonly List<int> _selection = new List<int>();
        int _index;
        int _savedDepth;

        public ProfileEditModel(TraDocument doc)
        {
            if (doc == null) throw new ArgumentNullException("doc");
            _doc = CrossEdit.Clone(doc);
        }

        /// <summary>El documento editado (el vivo, no una copia).</summary>
        public TraDocument Document { get { return _doc; } }

        /// <summary>True si el documento difiere de como se abrió o se guardó por última vez.</summary>
        public bool Modified { get { return _undo.Count != _savedDepth; } }

        public int ProfileCount { get { return _doc.Profiles.Count; } }
        public int ProfileIndex { get { return _index; } }
        public TraProfile Current { get { return _index >= 0 && _index < _doc.Profiles.Count ? _doc.Profiles[_index] : null; } }
        public double Pk { get { var c = Current; return c == null ? double.NaN : c.Pk; } }
        public List<double> Pks { get { return _doc.Profiles.Select(p => p.Pk).ToList(); } }

        // ------------------------------------------------------------------ Navegación

        public bool GoToIndex(int index)
        {
            if (index < 0 || index >= _doc.Profiles.Count) return false;
            _index = index; _selection.Clear();
            return true;
        }

        /// <summary>Va al corte de un PK (a menos de 0,5 mm); false si no hay ninguno (el corte actual no cambia).</summary>
        public bool GoToPk(double pk)
        {
            int i = FindProfile(pk);
            return i >= 0 && GoToIndex(i);
        }

        public bool First() { return _index != 0 && GoToIndex(0); }
        public bool Last() { return _index != _doc.Profiles.Count - 1 && GoToIndex(_doc.Profiles.Count - 1); }
        public bool Next() { return GoToIndex(_index + 1); }
        public bool Previous() { return GoToIndex(_index - 1); }

        int FindProfile(double pk)
        {
            for (int i = 0; i < _doc.Profiles.Count; i++) if (Math.Abs(_doc.Profiles[i].Pk - pk) <= PkTol) return i;
            return -1;
        }

        // ------------------------------------------------------------------ Selección

        public IList<int> Selection { get { return _selection.AsReadOnly(); } }

        /// <summary>Selecciona vértices del corte actual (índices válidos, sin repetir, ordenados).</summary>
        public void Select(IEnumerable<int> indices)
        {
            _selection.Clear();
            var c = Current;
            if (c == null || indices == null) return;
            _selection.AddRange(indices.Where(i => i >= 0 && i < c.Points.Count).Distinct().OrderBy(i => i));
        }

        // ------------------------------------------------------------------ Reglas

        /// <summary>True si el vértice está a menos de 1 mm del eje: ese vértice no se elimina ni cambia de distancia.</summary>
        public bool IsAxisVertex(int index)
        {
            var c = Current;
            return c != null && index >= 0 && index < c.Points.Count && Math.Abs(c.Points[index].Offset) < CrossGenerate.AxisTolerance;
        }

        static bool Finite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }

        static List<TraPoint> Copy(IEnumerable<TraPoint> pts)
        {
            return pts.Select(t => new TraPoint { Offset = t.Offset, Elevation = t.Elevation, Layer = t.Layer, Line = t.Line }).ToList();
        }

        // ------------------------------------------------------------------ Operaciones sobre el corte actual

        ProfileEditResult NoProfile() { return ProfileEditResult.Fail("No hay ningún corte."); }

        /// <summary>Aplica un cambio de los vértices del corte actual: registra deshacer y vacía rehacer y la selección.</summary>
        void Commit(TraProfile p, List<TraPoint> after)
        {
            var before = Copy(p.Points);
            p.Points.Clear(); p.Points.AddRange(after);
            Push(new Entry { Pk = p.Pk, Before = before, After = Copy(after) });
        }

        void Push(Entry e)
        {
            if (_undo.Count < _savedDepth) _savedDepth = -1; // el estado guardado ya no se puede alcanzar con deshacer/rehacer
            _undo.Add(e); _redo.Clear(); _selection.Clear();
        }

        /// <summary>Mueve un vértice: la distancia queda entre la del anterior y la del siguiente (a 1 mm como mínimo); el del eje solo cambia de cota.</summary>
        public ProfileEditResult MoveVertex(int index, double offset, double elevation)
        {
            var p = Current; if (p == null) return NoProfile();
            if (index < 0 || index >= p.Points.Count) return ProfileEditResult.Fail("Vértice fuera de rango.");
            if (!Finite(offset) || !Finite(elevation)) return ProfileEditResult.Fail("La distancia y la cota deben ser números finitos.");
            var after = Copy(p.Points);
            string msg = "";
            double d = offset;
            if (IsAxisVertex(index))
            {
                d = after[index].Offset;
                if (Math.Abs(offset - d) > 1e-9) msg = "El vértice del eje solo cambia de cota.";
            }
            else
            {
                double lo = index > 0 ? after[index - 1].Offset + MinGap : double.NegativeInfinity;
                double hi = index < after.Count - 1 ? after[index + 1].Offset - MinGap : double.PositiveInfinity;
                if (lo > hi) return ProfileEditResult.Fail("No hay sitio entre los vértices vecinos.");
                if (d < lo) { d = lo; msg = "La distancia se limitó a la del vértice anterior (mínimo 1 mm)."; }
                else if (d > hi) { d = hi; msg = "La distancia se limitó a la del vértice siguiente (mínimo 1 mm)."; }
            }
            after[index].Offset = d; after[index].Elevation = elevation;
            Commit(p, after);
            return ProfileEditResult.Done(index, 1, msg);
        }

        public ProfileEditResult SetCode(int index, string code)
        {
            var p = Current; if (p == null) return NoProfile();
            if (index < 0 || index >= p.Points.Count) return ProfileEditResult.Fail("Vértice fuera de rango.");
            if (code != null && code.IndexOfAny(new[] { '\r', '\n' }) >= 0) return ProfileEditResult.Fail("El código no puede tener saltos de línea.");
            if ((p.Points[index].Layer ?? "") == (code ?? "")) return ProfileEditResult.Done(index, 0, "Sin cambios.");
            var after = Copy(p.Points);
            after[index].Layer = code;
            Commit(p, after);
            return ProfileEditResult.Done(index, 1);
        }

        /// <summary>Inserta un vértice en su sitio por distancia; sin código se toma el del vértice anterior (o el siguiente, o el código por defecto).</summary>
        public ProfileEditResult InsertVertex(double offset, double elevation, string code = null)
        {
            var p = Current; if (p == null) return NoProfile();
            if (!Finite(offset) || !Finite(elevation)) return ProfileEditResult.Fail("La distancia y la cota deben ser números finitos.");
            var after = Copy(p.Points);
            if (after.Any(t => Math.Abs(t.Offset - offset) < MinGap)) return ProfileEditResult.Fail("Ya hay un vértice a esa distancia (mínimo 1 mm entre vértices).");
            int pos = after.FindIndex(t => t.Offset > offset);
            if (pos < 0) pos = after.Count;
            if (code == null)
                code = pos > 0 ? (after[pos - 1].Layer ?? DefaultCode) : after.Count > 0 ? (after[0].Layer ?? DefaultCode) : DefaultCode;
            after.Insert(pos, new TraPoint { Offset = offset, Elevation = elevation, Layer = code });
            Commit(p, after);
            return ProfileEditResult.Done(pos, 1);
        }

        public ProfileEditResult DeleteVertex(int index)
        {
            var p = Current; if (p == null) return NoProfile();
            if (index < 0 || index >= p.Points.Count) return ProfileEditResult.Fail("Vértice fuera de rango.");
            if (IsAxisVertex(index)) return ProfileEditResult.Fail("El vértice del eje no se puede eliminar.");
            if (p.Points.Count == 1) return ProfileEditResult.Fail("No se puede dejar un corte sin vértices: elimine el PK.");
            var after = Copy(p.Points);
            after.RemoveAt(index);
            Commit(p, after);
            return ProfileEditResult.Done(index, 1);
        }

        /// <summary>Elimina los vértices de los índices dados salvo el del eje; falla si no quedaría ninguno o no hay nada que quitar.</summary>
        ProfileEditResult RemoveIndices(TraProfile p, ISet<int> remove, string none)
        {
            var after = new List<TraPoint>();
            int removed = 0, first = -1;
            for (int i = 0; i < p.Points.Count; i++)
            {
                if (remove.Contains(i) && !IsAxisVertex(i)) { removed++; if (first < 0) first = i; }
                else after.Add(p.Points[i]);
            }
            if (removed == 0) return ProfileEditResult.Fail(none);
            if (after.Count == 0) return ProfileEditResult.Fail("No se puede dejar un corte sin vértices: elimine el PK.");
            Commit(p, Copy(after));
            return ProfileEditResult.Done(first, removed, IsAxisInSet(remove, p) ? "El vértice del eje se conserva." : "");
        }

        bool IsAxisInSet(ISet<int> set, TraProfile p)
        {
            for (int i = 0; i < p.Points.Count; i++) if (set.Contains(i) && Math.Abs(p.Points[i].Offset) < CrossGenerate.AxisTolerance) return true;
            return false;
        }

        /// <summary>Elimina los vértices de un rango de índices (en cualquier orden), salvo el del eje.</summary>
        public ProfileEditResult DeleteRange(int from, int to)
        {
            var p = Current; if (p == null) return NoProfile();
            int a = Math.Min(from, to), b = Math.Max(from, to);
            if (a < 0 || b >= p.Points.Count) return ProfileEditResult.Fail("Rango fuera de los vértices del corte.");
            var set = new HashSet<int>(Enumerable.Range(a, b - a + 1));
            return RemoveIndices(p, set, "El rango solo contiene el vértice del eje.");
        }

        /// <summary>Elimina los vértices dentro de una ventana (distancia y cota), salvo el del eje.</summary>
        public ProfileEditResult DeleteInWindow(double offsetMin, double offsetMax, double elevationMin, double elevationMax)
        {
            var p = Current; if (p == null) return NoProfile();
            if (!Finite(offsetMin) || !Finite(offsetMax) || !Finite(elevationMin) || !Finite(elevationMax)) return ProfileEditResult.Fail("La ventana debe tener valores finitos.");
            double x0 = Math.Min(offsetMin, offsetMax), x1 = Math.Max(offsetMin, offsetMax), z0 = Math.Min(elevationMin, elevationMax), z1 = Math.Max(elevationMin, elevationMax);
            var set = new HashSet<int>();
            for (int i = 0; i < p.Points.Count; i++)
                if (p.Points[i].Offset >= x0 && p.Points[i].Offset <= x1 && p.Points[i].Elevation >= z0 && p.Points[i].Elevation <= z1) set.Add(i);
            return RemoveIndices(p, set, "No hay vértices en la ventana.");
        }

        /// <summary>Elimina los vértices seleccionados (salvo el del eje).</summary>
        public ProfileEditResult DeleteSelected()
        {
            var p = Current; if (p == null) return NoProfile();
            if (_selection.Count == 0) return ProfileEditResult.Fail("No hay vértices seleccionados.");
            return RemoveIndices(p, new HashSet<int>(_selection), "Solo está seleccionado el vértice del eje.");
        }

        // ------------------------------------------------------------------ Operaciones sobre el documento

        /// <summary>
        /// Dibujar una polilínea: crea el corte del PK con esos vértices o, si ya existe, los sustituye (los vértices se ordenan por distancia y, sin código, llevan el código por defecto).
        /// Pasa a ser el corte actual.
        /// </summary>
        public ProfileEditResult ReplaceProfile(double pk, IList<TraPoint> points)
        {
            if (!Finite(pk)) return ProfileEditResult.Fail("El PK debe ser un número finito.");
            if (points == null || points.Count == 0) return ProfileEditResult.Fail("La polilínea no tiene vértices.");
            foreach (var t in points) if (!Finite(t.Offset) || !Finite(t.Elevation)) return ProfileEditResult.Fail("Los vértices deben ser números finitos.");
            var after = Copy(points).OrderBy(t => t.Offset).ToList();
            foreach (var t in after) if (t.Layer == null) t.Layer = DefaultCode;
            for (int i = 1; i < after.Count; i++)
                if (after[i].Offset - after[i - 1].Offset < MinGap) return ProfileEditResult.Fail("Dos vértices de la polilínea están a la misma distancia (mínimo 1 mm).");
            // Si la polilínea cruza el eje y no tiene vértice en él, se añade uno con la cota interpolada (como «Interpolar cota de eje» al obtener los cortes)
            if (after[0].Offset < -CrossGenerate.AxisTolerance && after[after.Count - 1].Offset > CrossGenerate.AxisTolerance && !after.Any(t => Math.Abs(t.Offset) < CrossGenerate.AxisTolerance))
            {
                int k = after.FindIndex(t => t.Offset > 0);
                var a = after[k - 1]; var b = after[k];
                double z = a.Elevation + (b.Elevation - a.Elevation) * (0 - a.Offset) / (b.Offset - a.Offset);
                after.Insert(k, new TraPoint { Offset = 0, Elevation = z, Layer = DefaultCode });
            }
            int idx = FindProfile(pk);
            var entry = new Entry { Pk = idx >= 0 ? _doc.Profiles[idx].Pk : pk, Before = idx >= 0 ? Copy(_doc.Profiles[idx].Points) : null, After = Copy(after) };
            ApplyState(entry.Pk, entry.After);
            Push(entry);
            return ProfileEditResult.Done(-1, after.Count);
        }

        /// <summary>
        /// Fusionar polilíneas: añade los puntos al corte actual. Con <paramref name="replaceRange"/> la polilínea sustituye antes los vértices que hay en su rango
        /// de distancias (salvo el del eje); sin él (fusión rápida) es una unión. Un punto a menos de 1 mm de un vértice lo sustituye; el vértice del eje se conserva.
        /// </summary>
        public ProfileEditResult MergePoints(IList<TraPoint> points, bool replaceRange)
        {
            var p = Current; if (p == null) return NoProfile();
            if (points == null || points.Count == 0) return ProfileEditResult.Fail("La polilínea no tiene vértices.");
            foreach (var t in points) if (!Finite(t.Offset) || !Finite(t.Elevation)) return ProfileEditResult.Fail("Los vértices deben ser números finitos.");
            var add = Copy(points).OrderBy(t => t.Offset).ToList();
            for (int i = 1; i < add.Count; i++)
                if (add[i].Offset - add[i - 1].Offset < MinGap) return ProfileEditResult.Fail("Dos vértices de la polilínea están a la misma distancia (mínimo 1 mm).");
            var result = Copy(p.Points);
            if (replaceRange)
            {
                double x0 = add[0].Offset, x1 = add[add.Count - 1].Offset;
                result.RemoveAll(t => t.Offset >= x0 && t.Offset <= x1 && Math.Abs(t.Offset) >= CrossGenerate.AxisTolerance);
            }
            int merged = 0;
            foreach (var t in add)
            {
                if (t.Layer == null) t.Layer = DefaultCode;
                int axisClash = result.FindIndex(q => Math.Abs(q.Offset - t.Offset) < MinGap && Math.Abs(q.Offset) < CrossGenerate.AxisTolerance);
                if (axisClash >= 0) continue; // el vértice del eje se conserva
                result.RemoveAll(q => Math.Abs(q.Offset - t.Offset) < MinGap);
                int pos = result.FindIndex(q => q.Offset > t.Offset);
                result.Insert(pos < 0 ? result.Count : pos, t);
                merged++;
            }
            if (merged == 0) return ProfileEditResult.Fail("Ningún punto de la polilínea se pudo añadir.");
            Commit(p, result);
            return ProfileEditResult.Done(-1, merged);
        }

        /// <summary>Elimina el corte actual (pasa al siguiente o, si era el último, al anterior); el último corte del fichero no se elimina.</summary>
        public ProfileEditResult DeleteProfile()
        {
            var p = Current; if (p == null) return NoProfile();
            if (_doc.Profiles.Count <= 1) return ProfileEditResult.Fail("El último corte del fichero no se puede eliminar.");
            var entry = new Entry { Pk = p.Pk, Before = Copy(p.Points), After = null };
            ApplyState(entry.Pk, null);
            Push(entry);
            return ProfileEditResult.Done(-1, entry.Before.Count);
        }

        /// <summary>Deja el corte del PK con esos vértices (null = sin corte); el corte actual pasa a ser ese o, si se quita, el más cercano.</summary>
        void ApplyState(double pk, List<TraPoint> state)
        {
            int idx = FindProfile(pk);
            if (state == null)
            {
                if (idx >= 0) _doc.Profiles.RemoveAt(idx);
                _index = Math.Max(0, Math.Min(idx < 0 ? _index : idx, _doc.Profiles.Count - 1));
                return;
            }
            if (idx >= 0)
            {
                var pr = _doc.Profiles[idx];
                pr.Points.Clear(); pr.Points.AddRange(Copy(state));
                _index = idx;
                return;
            }
            var np = new TraProfile { Pk = pk };
            np.Points.AddRange(Copy(state));
            int pos = _doc.Profiles.FindIndex(q => q.Pk > pk);
            if (pos < 0) pos = _doc.Profiles.Count;
            _doc.Profiles.Insert(pos, np);
            _index = pos;
        }

        // ------------------------------------------------------------------ Deshacer y rehacer

        public bool CanUndo { get { return _undo.Count > 0; } }
        public bool CanRedo { get { return _redo.Count > 0; } }

        public ProfileEditResult Undo()
        {
            if (_undo.Count == 0) return ProfileEditResult.Fail("No hay nada que deshacer.");
            var e = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            ApplyState(e.Pk, e.Before);
            _redo.Add(e); _selection.Clear();
            return ProfileEditResult.Done(-1, 0);
        }

        public ProfileEditResult Redo()
        {
            if (_redo.Count == 0) return ProfileEditResult.Fail("No hay nada que rehacer.");
            var e = _redo[_redo.Count - 1];
            _redo.RemoveAt(_redo.Count - 1);
            ApplyState(e.Pk, e.After);
            _undo.Add(e); _selection.Clear();
            return ProfileEditResult.Done(-1, 0);
        }

        // ------------------------------------------------------------------ Guardar

        /// <summary>Guarda el documento con el formato estándar de IM-Terra (como <see cref="CrossEdit.Save"/>), con copia .BAK si se pide; devuelve la ruta de la copia o null.</summary>
        public string Save(string path, bool backup)
        {
            string bak = CrossEdit.Save(_doc, path, backup);
            _savedDepth = _undo.Count;
            return bak;
        }
    }
}
