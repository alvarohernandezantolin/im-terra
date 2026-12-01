using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using Polyline = Autodesk.AutoCAD.DatabaseServices.Polyline;
using IMTerra.Core;

namespace IMTerra.Cad
{
    /// <summary>
    /// Gráficos provisionales (trazados de pista, polígonos de zona...) que, a diferencia de Editor.DrawVector,
    /// no desaparecen al hacer zoom o encuadre. Se borran al desechar el objeto.
    /// </summary>
    public sealed class TempGraphics : IDisposable
    {
        readonly List<Drawable> _items = new List<Drawable>();
        readonly IntegerCollection _vports = new IntegerCollection();

        static TransientManager Tm => TransientManager.CurrentTransientManager;

        /// <summary>
        /// Vértices sin repetidos consecutivos (AutoCAD rechaza con eDegenerateGeometry una polilínea con dos
        /// vértices en el mismo sitio, p. ej. justo después de un clic, con el cursor sobre el punto pinchado).
        /// </summary>
        static List<Point2d> Clean(IList<XYZ> pts, bool closed)
        {
            var res = new List<Point2d>();
            foreach (var p in pts)
            {
                var q = new Point2d(p.X, p.Y);
                if (res.Count == 0 || res[res.Count - 1].GetDistanceTo(q) > 1e-6) res.Add(q);
            }
            if (closed && res.Count > 2 && res[0].GetDistanceTo(res[res.Count - 1]) <= 1e-6) res.RemoveAt(res.Count - 1);
            return res;
        }

        /// <summary>
        /// Añade una polilínea (cerrada o no) con el color ACI dado. Si los puntos no forman una línea, no se ve
        /// hasta que se actualice, pero se guarda igualmente (para que RemoveLast siga emparejado).
        /// </summary>
        public Polyline AddPolyline(IList<XYZ> pts, short color, bool closed = false, double elevation = 0, double width = 0)
        {
            var v = Clean(pts, closed);
            var pl = new Polyline();
            for (int i = 0; i < v.Count; i++) pl.AddVertexAt(i, v[i], 0, 0, 0);
            pl.Closed = closed && v.Count >= 3;
            if (width > 0 && v.Count >= 2) pl.ConstantWidth = width;
            pl.ColorIndex = color;
            pl.Elevation = elevation;
            _items.Add(pl);
            if (v.Count >= 2)
                try { Tm.AddTransient(pl, TransientDrawingMode.DirectTopmost, 128, _vports); _shown.Add(pl); }
                catch { /* la vista previa es sólo una ayuda: nunca debe interrumpir el comando */ }
            return pl;
        }

        readonly HashSet<Drawable> _shown = new HashSet<Drawable>();

        /// <summary>Sustituye los vértices de una polilínea provisional ya añadida (sin dejarla nunca vacía).</summary>
        public void Update(Polyline pl, IList<XYZ> pts, bool closed)
        {
            var v = Clean(pts, closed);
            if (v.Count < 2) return; // se mantiene lo que había
            try
            {
                int n = pl.NumberOfVertices;
                for (int i = 0; i < Math.Min(n, v.Count); i++) pl.SetPointAt(i, v[i]);
                for (int i = n; i < v.Count; i++) pl.AddVertexAt(i, v[i], 0, 0, 0);
                while (pl.NumberOfVertices > v.Count) pl.RemoveVertexAt(pl.NumberOfVertices - 1);
                pl.Closed = closed && v.Count >= 3;
                if (_shown.Contains(pl)) Tm.UpdateTransient(pl, _vports);
                else { Tm.AddTransient(pl, TransientDrawingMode.DirectTopmost, 128, _vports); _shown.Add(pl); }
            }
            catch { /* vista previa: se ignora */ }
        }

        public void Remove(Drawable d)
        {
            if (!_items.Remove(d)) return;
            if (_shown.Remove(d)) try { Tm.EraseTransient(d, _vports); } catch { }
            d.Dispose();
        }

        public void RemoveLast()
        {
            if (_items.Count > 0) Remove(_items[_items.Count - 1]);
        }

        public void Dispose()
        {
            foreach (var d in _items)
            {
                if (_shown.Contains(d)) try { Tm.EraseTransient(d, _vports); } catch { }
                d.Dispose();
            }
            _items.Clear();
            _shown.Clear();
        }
    }
}
