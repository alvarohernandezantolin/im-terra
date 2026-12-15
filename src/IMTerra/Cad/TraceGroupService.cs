using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>Un grupo leído del dibujo: las entidades en orden, sus elementos y los avisos de la lectura.</summary>
    public sealed class TraceGroupData
    {
        public readonly List<ObjectId> Ids = new List<ObjectId>();
        public readonly TraceGroup Group = new TraceGroup();
        public readonly List<string> Warnings = new List<string>();
        /// <summary>Índice del elemento designado.</summary>
        public int Picked;
        /// <summary>Si algún elemento lleva datos de el programa de referencia (XDATA <c>REF</c>).</summary>
        public bool AnyRef;
        public bool Grouped { get { return Ids.Count > 1; } }
    }

    /// <summary>
    /// Agrupaciones de elementos de trazado en el dibujo (spec 057, RF-11 y RF-20): lectura de la cadena de manejadores anterior/siguiente
    /// (datos <c>ALIN</c> de IM-Terra o XDATA <c>REF</c> de el programa de referencia, o una mezcla) y aplicación de un <see cref="TraceEdit"/> en una transacción,
    /// cambiando en el sitio las entidades que se conservan (D-2, P-4).
    /// </summary>
    public static class TraceGroupService
    {
        /// <summary>Datos del elemento de una entidad (null si no es un elemento de trazado).</summary>
        public static TraceData Data(Transaction tr, ObjectId id)
        {
            if (id.IsNull || id.IsErased) return null;
            var o = tr.GetObject(id, OpenMode.ForRead) as Entity;
            if (o == null) return null;
            var d = TraceService.ReadData(o);
            return d != null && d.Element != null ? d : null;
        }

        static string H(ObjectId id) { return id.Handle.ToString(); }

        static bool SameHandle(string a, ObjectId id)
        {
            if (string.IsNullOrEmpty(a)) return false;
            try { return Convert.ToInt64(a, 16) == id.Handle.Value; } catch { return false; }
        }

        /// <summary>
        /// Lee la agrupación del elemento: recorre los enlaces hacia atrás hasta el primero y después hacia delante. Un enlace que no existe o
        /// que no apunta de vuelta corta el grupo (aviso); un grupo cerrado se lee abierto desde el designado (aviso). null si no es un elemento.
        /// </summary>
        public static TraceGroupData Read(Transaction tr, Database db, ObjectId id)
        {
            var d0 = Data(tr, id);
            if (d0 == null) return null;
            var back = new List<Tuple<ObjectId, TraceData>>();
            var seen = new HashSet<ObjectId> { id };
            var res = new TraceGroupData();
            bool closed = false;
            var cur = Tuple.Create(id, d0);
            while (!string.IsNullOrEmpty(cur.Item2.Prev))
            {
                ObjectId pid;
                if (!TraceService.TryId(db, cur.Item2.Prev, out pid)) { res.Warnings.Add("Enlace roto: el anterior (" + cur.Item2.Prev + ") no existe; el grupo empieza en " + H(cur.Item1) + "."); break; }
                if (seen.Contains(pid)) { closed = true; break; }
                var pd = Data(tr, pid);
                if (pd == null || !SameHandle(pd.Next, cur.Item1)) { res.Warnings.Add("Enlace roto: " + cur.Item2.Prev + " no enlaza de vuelta con " + H(cur.Item1) + "; el grupo empieza ahí."); break; }
                seen.Add(pid);
                cur = Tuple.Create(pid, pd);
                back.Add(cur);
            }
            back.Reverse();
            var chain = new List<Tuple<ObjectId, TraceData>>(back) { Tuple.Create(id, d0) };
            res.Picked = back.Count;
            cur = chain[chain.Count - 1];
            while (!closed && !string.IsNullOrEmpty(cur.Item2.Next))
            {
                ObjectId nid;
                if (!TraceService.TryId(db, cur.Item2.Next, out nid)) { res.Warnings.Add("Enlace roto: el siguiente (" + cur.Item2.Next + ") no existe; el grupo acaba en " + H(cur.Item1) + "."); break; }
                if (seen.Contains(nid)) { closed = true; break; }
                var nd = Data(tr, nid);
                if (nd == null || !SameHandle(nd.Prev, cur.Item1)) { res.Warnings.Add("Enlace roto: " + cur.Item2.Next + " no enlaza de vuelta con " + H(cur.Item1) + "; el grupo acaba ahí."); break; }
                seen.Add(nid);
                cur = Tuple.Create(nid, nd);
                chain.Add(cur);
            }
            if (closed) res.Warnings.Add("La agrupación está cerrada (el último enlaza con el primero): se lee abierta.");
            foreach (var c in chain)
            {
                res.Ids.Add(c.Item1);
                res.Group.Elements.Add(c.Item2.Element);
                res.AnyRef |= !c.Item2.Own;
            }
            return res;
        }

        /// <summary>Cambia la entidad en el sitio si es del tipo del elemento (LINE, ARC o polilínea ligera de la clotoide). false si hay que sustituirla.</summary>
        static bool Fit(Entity o, TraceElement e, TraceConfig c)
        {
            if (e.Kind == TraceKind.Line && o is Line) { TraceService.Reshape(o, e); return true; }
            if (e.Kind == TraceKind.Arc && o is Arc) { TraceService.Reshape(o, e); return true; }
            if (e.Kind == TraceKind.Clothoid && o is Polyline pl)
            {
                var pts = e.Sample(c.Interval);
                while (pl.NumberOfVertices > pts.Count) pl.RemoveVertexAt(pl.NumberOfVertices - 1);
                for (int i = 0; i < pts.Count; i++)
                {
                    var p = new Point2d(pts[i][0], pts[i][1]);
                    if (i < pl.NumberOfVertices) { pl.SetPointAt(i, p); pl.SetBulgeAt(i, 0); }
                    else pl.AddVertexAt(i, p, 0, 0, 0);
                }
                return true;
            }
            return false;
        }

        /// <summary>
        /// Aplica el resultado de una operación a las entidades <paramref name="inputs"/> (las de la operación, en su orden): cambia en el sitio
        /// las que se conservan, crea las nuevas, borra las que sobran (o, con <paramref name="keepUnused"/>, las deja sueltas), pone la capa y
        /// los colores de la configuración y escribe los datos con PK y enlaces. Devuelve las entidades del resultado y si se quitó XDATA de el programa de referencia.
        /// </summary>
        public static List<ObjectId> Apply(Transaction tr, Database db, IList<ObjectId> inputs, TraceEdit ed, TraceConfig c, out bool refRemoved, bool keepUnused = false)
        {
            refRemoved = false;
            var layer = CadUtil.EnsureLayer(tr, db, c.Layer, 7);
            BlockTableRecord ms = null;
            var used = new HashSet<int>();
            var ids = new List<ObjectId>();
            var ents = new List<Entity>();
            for (int k = 0; k < ed.Elements.Count; k++)
            {
                var e = ed.Elements[k];
                int src = ed.Source[k];
                Entity ent = null; ObjectId id = ObjectId.Null;
                if (src >= 0 && src < inputs.Count && used.Add(src))
                {
                    id = inputs[src];
                    ent = (Entity)tr.GetObject(id, OpenMode.ForWrite);
                    if (!Fit(ent, e, c))
                    {
                        // otro tipo de entidad (p. ej., la clotoide POLYLINE de el programa de referencia): se sustituye y se rehacen los enlaces
                        ent.Erase();
                        ent = null;
                    }
                }
                if (ent == null)
                {
                    if (ms == null) ms = CadUtil.ModelSpace(tr, db);
                    ent = TraceService.MakeEntity(e, c);
                    id = CadUtil.Add(tr, ms, ent);
                }
                ent.LayerId = layer;
                ent.ColorIndex = TraceService.ColorFor(e.Kind, c);
                ids.Add(id); ents.Add(ent);
            }
            for (int k = 0; k < ents.Count; k++)
            {
                string prev = k > 0 && !ed.Breaks.Contains(k) ? H(ids[k - 1]) : null;
                string next = k + 1 < ents.Count && !ed.Breaks.Contains(k + 1) ? H(ids[k + 1]) : null;
                refRemoved |= TraceService.WriteData(tr, db, ents[k], ed.Elements[k], prev, next);
            }
            for (int i = 0; i < inputs.Count; i++)
            {
                if (used.Contains(i) || inputs[i].IsErased) continue;
                var o = (Entity)tr.GetObject(inputs[i], OpenMode.ForWrite);
                if (!keepUnused) { o.Erase(); continue; }
                var d = TraceService.ReadData(o);
                if (d != null && d.Element != null) { d.Element.Pk = 0; refRemoved |= TraceService.WriteData(tr, db, o, d.Element, null, null); }
            }
            return ids;
        }

        /// <summary>Dibuja elementos nuevos encadenados con sus PK (copias, elementos de un eje) y devuelve sus entidades.</summary>
        public static List<ObjectId> Draw(Transaction tr, Database db, IList<TraceElement> elements, TraceConfig c)
        {
            var ed = new TraceEdit();
            foreach (var e in elements) ed.Add(e, -1);
            bool refData;
            return Apply(tr, db, new ObjectId[0], ed, c, out refData);
        }

        /// <summary>Suelta los elementos (enlaces vacíos y PK 0, como el programa de referencia; conservan su manejador). Con <paramref name="release"/> solo esos, y el resto queda en grupos consecutivos.</summary>
        public static int Ungroup(Transaction tr, Database db, TraceGroupData g, ICollection<ObjectId> release = null)
        {
            int n = 0;
            for (int k = 0; k < g.Ids.Count; k++)
            {
                bool free = release == null || release.Contains(g.Ids[k]);
                var o = (Entity)tr.GetObject(g.Ids[k], OpenMode.ForWrite);
                var e = g.Group.Elements[k].Clone();
                string prev = null, next = null;
                if (free) { e.Pk = 0; n++; }
                else
                {
                    if (k > 0 && !release.Contains(g.Ids[k - 1])) prev = H(g.Ids[k - 1]);
                    if (k + 1 < g.Ids.Count && !release.Contains(g.Ids[k + 1])) next = H(g.Ids[k + 1]);
                }
                TraceService.WriteData(tr, db, o, e, prev, next);
            }
            return n;
        }
    }
}
