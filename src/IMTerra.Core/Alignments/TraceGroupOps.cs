using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Resultado de una operación sobre un grupo (spec 057, P-2 y P-4): los elementos resultantes en orden, de qué elemento de entrada viene
    /// cada uno (para cambiar la misma entidad en el sitio) y dónde se corta la cadena.
    /// </summary>
    public sealed class TraceEdit
    {
        public readonly List<TraceElement> Elements = new List<TraceElement>();
        /// <summary>Índice del elemento de entrada que se conserva en cada resultado (−1 = nuevo). En *Sustituir*, índices del destino y luego del tramo.</summary>
        public readonly List<int> Source = new List<int>();
        /// <summary>Índices del resultado que no se enlazan con el anterior (empiezan otro grupo).</summary>
        public readonly HashSet<int> Breaks = new HashSet<int>();
        public string Message;

        public void Add(TraceElement e, int source) { Elements.Add(e); Source.Add(source); }
    }

    /// <summary>Elemento que no entra en el grupo al agrupar, con el motivo de el programa de referencia [MSG 15] (D-10).</summary>
    public sealed class TraceRejected
    {
        public int Index;
        public string Message;
    }

    /// <summary>Resultado de *Agrupar* (RF-5).</summary>
    public sealed class TraceChain
    {
        public TraceGroup Group = new TraceGroup();
        /// <summary>Índice de entrada de cada elemento del grupo.</summary>
        public readonly List<int> Source = new List<int>();
        /// <summary>Si cada elemento del grupo se ha invertido.</summary>
        public readonly List<bool> Inverted = new List<bool>();
        public readonly List<TraceRejected> Rejected = new List<TraceRejected>();
        public readonly List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// Operaciones de edición y agrupación de elementos de trazado (spec 057, RF-2 a RF-9), sin CAD. No cambian la entrada: devuelven
    /// elementos nuevos. Los errores salen como <see cref="TraceException"/> con los mensajes de el programa de referencia (<c>alin.msg</c> 9-15) cuando los hay.
    /// </summary>
    public static class TraceGroupOps
    {
        const double Tol = TraceFit.Tol, AngTol = TraceFit.AngTol;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static bool Near(double x1, double y1, double x2, double y2) { return (x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2) <= Tol * Tol; }
        static bool SameAz(double a, double b) { return Math.Abs(AxisMath.DiffGon(a, b)) <= AngTol; }
        static string KindName(TraceKind k) { return k == TraceKind.Line ? "Recta" : k == TraceKind.Arc ? "Curva" : "Clotoide"; }

        static List<TraceElement> Clones(IEnumerable<TraceElement> els) { return els.Select(e => e.Clone()).ToList(); }

        // ------------------------------------------------------------- partir y unir (RF-2, RF-3)

        /// <summary>Distancia desde el inicio del elemento al punto más próximo a (x, y) sobre él (RF-2: corte por punto).</summary>
        public static double Project(TraceElement e, double x, double y)
        {
            const int n = 400;
            double best = 0, bd = double.MaxValue;
            for (int i = 0; i <= n; i++)
            {
                double s = e.Length * i / n, d = Dist2(e, s, x, y);
                if (d < bd) { bd = d; best = s; }
            }
            double lo = Math.Max(0, best - e.Length / n), hi = Math.Min(e.Length, best + e.Length / n);
            for (int it = 0; it < 80; it++)
            {
                double m1 = lo + (hi - lo) / 3, m2 = hi - (hi - lo) / 3;
                if (Dist2(e, m1, x, y) < Dist2(e, m2, x, y)) hi = m2; else lo = m1;
            }
            return (lo + hi) / 2;
        }

        static double Dist2(TraceElement e, double s, double x, double y)
        {
            double px, py, a; e.PointAt(s, out px, out py, out a);
            return (px - x) * (px - x) + (py - y) * (py - y);
        }

        /// <summary>Parte un elemento a la distancia s de su inicio (RF-2): la recta y la curva en dos del mismo tipo; la clotoide en R1↔Rm y Rm↔R2 con el mismo A.</summary>
        public static void Split(TraceElement e, double s, out TraceElement first, out TraceElement second)
        {
            if (!(s > Tol) || !(s < e.Length - Tol)) throw new TraceException("El punto de corte está fuera del elemento o en uno de sus extremos");
            double x, y, az; e.PointAt(s, out x, out y, out az);
            double rm = e.RadiusAt(s);
            first = e.Clone(); first.Length = s;
            second = e.Clone(); second.X = x; second.Y = y; second.Azimuth = az; second.Length = e.Length - s; second.Pk = e.Pk + s;
            if (e.Kind == TraceKind.Clothoid) { first.Rs = rm; second.Re = rm; }
        }

        /// <summary>*Partir* dentro de un grupo (RF-2, RF-14): el original queda como primera parte (P-4); con <paramref name="breakGroup"/> («¿Partir agrupacion? S») la cadena se corta y cada parte conserva sus PK.</summary>
        public static TraceEdit SplitGroup(TraceGroup g, int index, double s, bool breakGroup)
        {
            var ed = new TraceEdit();
            for (int i = 0; i < g.Count; i++)
            {
                if (i != index) { ed.Add(g.Elements[i].Clone(), i); continue; }
                TraceElement a, b;
                Split(g.Elements[i], s, out a, out b);
                ed.Add(a, i);
                if (breakGroup) ed.Breaks.Add(ed.Elements.Count);
                ed.Add(b, -1);
            }
            ed.Message = KindName(g.Elements[index].Kind) + " partida en dos.";
            return ed;
        }

        /// <summary>*Unir* (RF-3): dos elementos distintos, consecutivos, del mismo tipo y con azimut continuo, en uno con el PK del primero.</summary>
        public static TraceElement Join(TraceElement a, TraceElement b, out string message)
        {
            if (ReferenceEquals(a, b)) throw new TraceException("Ambos elementos deben ser distintos");
            if (a.Kind != b.Kind) throw new TraceException("Ambos elementos deben ser del mismo tipo");
            double ax, ay, bx, by; a.EndPoint(out ax, out ay); b.EndPoint(out bx, out by);
            if (!Near(ax, ay, b.X, b.Y))
            {
                if (Near(bx, by, a.X, a.Y)) { var t = a; a = b; b = t; a.EndPoint(out ax, out ay); }
                else throw new TraceException("Los elementos no tienen un punto en comun.");
            }
            if (!SameAz(a.EndAzimuth, b.Azimuth)) throw new TraceException("Los azimuts no son iguales");
            TraceElement r;
            if (a.Kind == TraceKind.Line) { r = TraceElement.NewLine(a.X, a.Y, a.Azimuth, a.Length + b.Length); message = "Dos rectas unidas"; }
            else if (a.Kind == TraceKind.Arc)
            {
                if (Math.Abs(a.Radius - b.Radius) > Tol) throw new TraceException("Los radios no son iguales");
                if (a.Length + b.Length >= 2 * Math.PI * Math.Abs(a.Radius) - Tol) throw new TraceException("La curva unida daría la vuelta completa");
                r = TraceElement.NewArc(a.X, a.Y, a.Azimuth, a.Radius, a.Length + b.Length); message = "Dos curvas unidas";
            }
            else
            {
                if (Math.Abs(a.A - b.A) > Tol) throw new TraceException("Los parámetros no son iguales");
                if (!TraceGroup.SameCurvature(a.CurvatureAt(a.Length), b.CurvatureAt(0))) throw new TraceException("Los radios no son iguales");
                r = TraceElement.NewClothoid(a.X, a.Y, a.Azimuth, a.Re, b.Rs, a.A);
                if (Math.Abs(r.Length - a.Length - b.Length) > Tol) throw new TraceException("Las clotoides no forman una sola clotoide");
                message = "Dos clotoides unidas";
            }
            r.Pk = a.Pk;
            return r;
        }

        // ------------------------------------------------------------- transformaciones (RF-4)

        /// <summary>Traslada los elementos (en el sitio).</summary>
        public static void Translate(IList<TraceElement> els, double dx, double dy)
        {
            foreach (var e in els) { e.X += dx; e.Y += dy; }
        }

        /// <summary>Gira los elementos (en el sitio) alrededor de (ox, oy) un ángulo en gon, positivo en sentido horario como los azimuts.</summary>
        public static void Rotate(IList<TraceElement> els, double ox, double oy, double deltaGon)
        {
            double f = AxisMath.GonToRad(deltaGon), c = Math.Cos(f), s = Math.Sin(f);
            foreach (var e in els)
            {
                double vx = e.X - ox, vy = e.Y - oy;
                e.X = ox + vx * c + vy * s;
                e.Y = oy - vx * s + vy * c;
                e.Azimuth = AxisMath.NormGon(e.Azimuth + deltaGon);
            }
        }

        /// <summary>*Girar* (RF-4): alrededor del origen del grupo hasta que el primer elemento tenga el azimut dado (absoluto, como el programa de referencia).</summary>
        public static void RotateTo(IList<TraceElement> els, double azimuthGon)
        {
            if (els.Count == 0) return;
            Rotate(els, els[0].X, els[0].Y, AxisMath.DiffGon(azimuthGon, els[0].Azimuth));
        }

        /// <summary>*Copiar* (RF-4): copia de los elementos i a j del grupo, incluidos y en cualquier orden, con sus PK.</summary>
        public static List<TraceElement> CopyRange(TraceGroup g, int i, int j)
        {
            if (i > j) { int t = i; i = j; j = t; }
            return Clones(g.Elements.Skip(i).Take(j - i + 1));
        }

        /// <summary>Mueve sin deformar los elementos para que el primero empiece en (x, y) con el azimut dado (en el sitio).</summary>
        static void Attach(IList<TraceElement> els, double x, double y, double azimuthGon)
        {
            if (els.Count == 0) return;
            var f = els[0];
            Rotate(els, f.X, f.Y, AxisMath.DiffGon(azimuthGon, f.Azimuth));
            Translate(els, x - f.X, y - f.Y);
        }

        // ------------------------------------------------------------- agrupar (RF-5)

        /// <summary>
        /// *Agrupar* (RF-5): empieza por el elemento con el extremo más próximo al origen (invertido si es su final) y encadena por extremos
        /// coincidentes, invirtiendo los que haga falta, mientras haya continuidad. Lo que no entra va en <see cref="TraceChain.Rejected"/> con su motivo.
        /// </summary>
        public static TraceChain Chain(IList<TraceElement> els, double ox, double oy, double pk0)
        {
            var res = new TraceChain();
            int n = els.Count;
            if (n == 0) return res;
            var used = new bool[n];
            int first = -1; bool firstRev = false; double bd = double.MaxValue;
            for (int i = 0; i < n; i++)
            {
                double ex, ey; els[i].EndPoint(out ex, out ey);
                double ds = (els[i].X - ox) * (els[i].X - ox) + (els[i].Y - oy) * (els[i].Y - oy), de = (ex - ox) * (ex - ox) + (ey - oy) * (ey - oy);
                if (ds < bd - 1e-12) { bd = ds; first = i; firstRev = false; }
                if (de < bd - 1e-12) { bd = de; first = i; firstRev = true; }
            }
            Take(res, els, used, first, firstRev);
            while (true)
            {
                var last = res.Group.Elements[res.Group.Count - 1];
                var cands = new List<Tuple<int, bool>>();
                for (int j = 0; j < n; j++)
                {
                    if (used[j]) continue;
                    for (int o = 0; o < 2; o++)
                    {
                        var c = o == 0 ? els[j] : els[j].Reversed();
                        if (TraceGroup.Joint(last, c, 1) == null) { cands.Add(Tuple.Create(j, o == 1)); break; }
                    }
                }
                if (cands.Count == 0) break;
                if (cands.Count > 1) res.Warnings.Add(string.Format(Inv, "ATENCION: Hay {0} posibles elementos en la posición {1}", cands.Count, res.Group.Count + 1));
                Take(res, els, used, cands[0].Item1, cands[0].Item2);
            }
            res.Group.Renumber(pk0);
            // motivos (D-10)
            var tail = res.Group.Elements[res.Group.Count - 1];
            for (int j = 0; j < n; j++)
            {
                if (used[j]) continue;
                string msg = "Hay elementos que no son conecutivos";
                for (int o = 0; o < 2; o++)
                {
                    var c = o == 0 ? els[j] : els[j].Reversed();
                    var jt = TraceGroup.Joint(tail, c, res.Group.Count);
                    if (jt != null && !jt.BadPoint)
                    {
                        msg = jt.BadAzimuth ? "Hay elementos con azimuts no tangenciados"
                            : string.Format(Inv, "No hay continuidad en la curvatura entre los elementos de trazado {0} y {1}", res.Group.Count, res.Group.Count + 1);
                        break;
                    }
                }
                res.Rejected.Add(new TraceRejected { Index = j, Message = msg });
            }
            return res;
        }

        static void Take(TraceChain res, IList<TraceElement> els, bool[] used, int j, bool reversed)
        {
            used[j] = true;
            res.Group.Elements.Add(reversed ? els[j].Reversed() : els[j].Clone());
            res.Source.Add(j); res.Inverted.Add(reversed);
        }

        /// <summary>Mensaje final de *Agrupar* [MSG 15,3].</summary>
        public static string ChainMessage(TraceChain c)
        {
            return string.Format(Inv, "{0} Elementos agrupados\nLongitud total {1:0.000}", c.Group.Count, c.Group.Length);
        }

        // ------------------------------------------------------------- adaptar y conectar (RF-6, RF-7)

        /// <summary>*Adaptar a Rectas* (RF-6): prolonga o recorta las rectas i y j del grupo hasta su intersección y quita lo que hay entre ellas.</summary>
        public static TraceEdit AdaptToLines(TraceGroup g, int i, int j)
        {
            if (i > j) { int t = i; i = j; j = t; }
            if (i == j || i < 0 || j >= g.Count || g.Elements[i].Kind != TraceKind.Line || g.Elements[j].Kind != TraceKind.Line)
                throw new TraceException("Seleccione dos rectas distintas de la agrupación");
            var l1 = g.Elements[i]; var l2 = g.Elements[j];
            double a1 = AxisMath.GonToRad(l1.Azimuth), a2 = AxisMath.GonToRad(l2.Azimuth);
            double u1x = Math.Sin(a1), u1y = Math.Cos(a1), u2x = Math.Sin(a2), u2y = Math.Cos(a2);
            double det = u1x * u2y - u1y * u2x;
            if (Math.Abs(det) < 1e-9) throw new TraceException("Las rectas son paralelas");
            double t1 = ((l2.X - l1.X) * u2y - (l2.Y - l1.Y) * u2x) / det;
            if (t1 <= Tol) throw new TraceException("La intersección queda detrás del inicio de la primera recta");
            double ix = l1.X + t1 * u1x, iy = l1.Y + t1 * u1y;
            double ex, ey; l2.EndPoint(out ex, out ey);
            double len2 = (ex - ix) * u2x + (ey - iy) * u2y;
            if (len2 <= Tol) throw new TraceException("La intersección queda delante del final de la segunda recta");
            var ed = new TraceEdit();
            for (int k = 0; k < i; k++) ed.Add(g.Elements[k].Clone(), k);
            ed.Add(TraceElement.NewLine(l1.X, l1.Y, l1.Azimuth, t1), i);
            ed.Add(TraceElement.NewLine(ix, iy, l2.Azimuth, len2), j);
            for (int k = j + 1; k < g.Count; k++) ed.Add(g.Elements[k].Clone(), k);
            TraceFit.AssignPk(ed.Elements, g.StartPk);
            ed.Message = string.Format(Inv, "Rectas adaptadas: {0} elementos eliminados", j - i - 1);
            return ed;
        }

        /// <summary>
        /// *Conectar* (RF-7): el extremo designado del elemento o grupo que se mueve (<paramref name="pickedEnd"/>: el final) se lleva al extremo
        /// del destino (<paramref name="toDestEnd"/>: su final), tangente, invirtiendo lo que haga falta y moviendo sin deformar. No agrupa.
        /// </summary>
        public static List<TraceElement> Connect(IList<TraceElement> moving, bool pickedEnd, TraceElement dest, bool toDestEnd)
        {
            var m = new TraceGroup(Clones(moving));
            bool reverse = toDestEnd ? pickedEnd : !pickedEnd;
            if (reverse) m = m.Reversed();
            var els = m.Elements;
            if (toDestEnd)
            {
                double x, y; dest.EndPoint(out x, out y);
                Attach(els, x, y, dest.EndAzimuth);
            }
            else
            {
                var last = els[els.Count - 1];
                double lx, ly; last.EndPoint(out lx, out ly);
                Rotate(els, lx, ly, AxisMath.DiffGon(dest.Azimuth, last.EndAzimuth));
                last.EndPoint(out lx, out ly);
                Translate(els, dest.X - lx, dest.Y - ly);
            }
            return els;
        }

        // ------------------------------------------------------------- edición dentro del grupo (RF-8)

        /// <summary>true si el elemento i es una curva entre dos rectas, con o sin clotoides a cada lado (vértice, D-4); da los índices de las rectas.</summary>
        public static bool IsVertex(TraceGroup g, int i, out int line1, out int line2)
        {
            line1 = line2 = -1;
            var els = g.Elements;
            if (i < 0 || i >= els.Count || els[i].Kind != TraceKind.Arc) return false;
            if (i >= 1 && els[i - 1].Kind == TraceKind.Line) line1 = i - 1;
            else if (i >= 2 && els[i - 1].Kind == TraceKind.Clothoid && els[i - 1].Re == 0 && els[i - 2].Kind == TraceKind.Line) line1 = i - 2;
            if (i + 1 < els.Count && els[i + 1].Kind == TraceKind.Line) line2 = i + 1;
            else if (i + 2 < els.Count && els[i + 1].Kind == TraceKind.Clothoid && els[i + 1].Rs == 0 && els[i + 2].Kind == TraceKind.Line) line2 = i + 2;
            return line1 >= 0 && line2 >= 0;
        }

        /// <summary>
        /// *Edición de Curva* (RF-8, D-4): la curva i, entre dos rectas, se recalcula como clotoide (A1) – curva (R) – clotoide (A2) entre las dos
        /// rectas tomadas infinitas, con A = 0 sin clotoide en ese lado. Las rectas se recortan o prolongan y los PK se renumeran.
        /// </summary>
        public static TraceEdit EditVertex(TraceGroup g, int arcIndex, double a1, double radius, double a2)
        {
            int i1, i2;
            if (!IsVertex(g, arcIndex, out i1, out i2)) throw new TraceException("La curva no está entre dos rectas");
            var l1 = g.Elements[i1]; var l2 = g.Elements[i2];
            double x1, y1, x2, y2; l1.EndPoint(out x1, out y1); l2.EndPoint(out x2, out y2);
            var r1 = TraceRef.Line(l1.X, l1.Y, x1, y1, l1.X, l1.Y);
            var r2 = TraceRef.Line(l2.X, l2.Y, x2, y2, x2, y2);
            var sol = TraceClothoids.CurveClothoidLines(r1, r2, radius, a1, a2, true);
            int oldIn = i1 + 1 < arcIndex ? i1 + 1 : -1, oldOut = arcIndex + 1 < i2 ? arcIndex + 1 : -1;
            var ed = new TraceEdit();
            for (int k = 0; k < i1; k++) ed.Add(g.Elements[k].Clone(), k);
            ed.Add(sol.Ref1, i1);
            bool afterArc = false;
            foreach (var e in sol.New)
            {
                if (e.Kind == TraceKind.Arc) { ed.Add(e, arcIndex); afterArc = true; }
                else if (!afterArc && e.Re == 0) ed.Add(e, oldIn);
                else ed.Add(e, oldOut);
            }
            ed.Add(sol.Ref2, i2);
            for (int k = i2 + 1; k < g.Count; k++) ed.Add(g.Elements[k].Clone(), k);
            TraceFit.AssignPk(ed.Elements, g.StartPk);
            ed.Message = sol.Message;
            return ed;
        }

        /// <summary>Editar un elemento del grupo (RF-8): sus datos nuevos y los siguientes se mueven sin deformarse para seguir continuos.</summary>
        public static TraceEdit EditElement(TraceGroup g, int index, TraceElement edited)
        {
            var ed = new TraceEdit();
            for (int k = 0; k < g.Count; k++) ed.Add(k == index ? edited.Clone() : g.Elements[k].Clone(), k);
            Reattach(ed.Elements, index + 1);
            TraceFit.AssignPk(ed.Elements, g.StartPk);
            return ed;
        }

        /// <summary>Mueve sin deformar los elementos desde <paramref name="from"/> hasta el final del anterior.</summary>
        static void Reattach(List<TraceElement> els, int from)
        {
            if (from <= 0 || from >= els.Count) return;
            var prev = els[from - 1];
            double x, y; prev.EndPoint(out x, out y);
            Attach(els.GetRange(from, els.Count - from), x, y, prev.EndAzimuth);
        }

        /// <summary>*Borrar* desde la lista (RF-8): se quita el elemento y los siguientes se mueven sin deformarse hasta el final del anterior.</summary>
        public static TraceEdit Remove(TraceGroup g, int index)
        {
            if (g.Count < 2) throw new TraceException("La agrupación debe tener al menos un elemento");
            var ed = new TraceEdit();
            for (int k = 0; k < g.Count; k++) if (k != index) ed.Add(g.Elements[k].Clone(), k);
            Reattach(ed.Elements, index);
            TraceFit.AssignPk(ed.Elements, g.StartPk);
            return ed;
        }

        /// <summary>*P.K.* (RF-8): cambia el PK inicial para que el elemento tenga el PK pedido (en el sitio).</summary>
        public static void SetPk(TraceGroup g, int index, double pk)
        {
            double offset = 0;
            for (int k = 0; k < index; k++) offset += g.Elements[k].Length;
            g.Renumber(pk - offset);
        }

        // ------------------------------------------------------------- sustituir (RF-9)

        /// <summary>Punto y azimut del nudo k del grupo: el inicio del elemento k, o el final del último si k = n.</summary>
        public static void Node(TraceGroup g, int k, out double x, out double y, out double az)
        {
            if (k < g.Count) { x = g.Elements[k].X; y = g.Elements[k].Y; az = g.Elements[k].Azimuth; return; }
            var l = g.Elements[g.Count - 1];
            l.EndPoint(out x, out y); az = l.EndAzimuth;
        }

        /// <summary>
        /// *Sustituir* (RF-9, D-5): el tramo se traslada hasta que su inicio coincide con el nudo <paramref name="node"/> del destino, con el mismo
        /// azimut; su final debe caer en un nudo posterior. Los elementos entre los dos nudos se sustituyen por los del tramo y los PK se renumeran.
        /// En <see cref="TraceEdit.Source"/>, los índices del tramo van después de los del destino.
        /// </summary>
        public static TraceEdit Substitute(TraceGroup dest, int node, IList<TraceElement> insert)
        {
            if (insert.Count == 0) throw new TraceException("El tramo a insertar está vacío");
            if (node < 0 || node >= dest.Count) throw new TraceException("Seleccione el destino");
            double nx, ny, naz; Node(dest, node, out nx, out ny, out naz);
            var ins = Clones(insert);
            Translate(ins, nx - ins[0].X, ny - ins[0].Y);
            if (!SameAz(ins[0].Azimuth, naz)) throw new TraceException("Los azimuts son distintos");
            var last = ins[ins.Count - 1];
            double ix, iy; last.EndPoint(out ix, out iy);
            int end = -1;
            for (int k = node + 1; k <= dest.Count && end < 0; k++)
            {
                double kx, ky, kaz; Node(dest, k, out kx, out ky, out kaz);
                if (Near(kx, ky, ix, iy)) end = k;
            }
            if (end < 0) throw new TraceException("El final del tramo no coincide con ningún nudo de la agrupación");
            double ex, ey, eaz; Node(dest, end, out ex, out ey, out eaz);
            if (!SameAz(last.EndAzimuth, eaz)) throw new TraceException("Los azimuts son distintos");
            var ed = new TraceEdit();
            for (int k = 0; k < node; k++) ed.Add(dest.Elements[k].Clone(), k);
            for (int k = 0; k < ins.Count; k++) ed.Add(ins[k], dest.Count + k);
            for (int k = end; k < dest.Count; k++) ed.Add(dest.Elements[k].Clone(), k);
            TraceFit.AssignPk(ed.Elements, dest.StartPk);
            ed.Message = string.Format(Inv, "{0} elementos sustituidos por {1}", end - node, ins.Count);
            return ed;
        }
    }
}
