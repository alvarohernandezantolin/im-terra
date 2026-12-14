using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    partial class Program
    {
        // Pruebas de la spec 052 (Calcular Talud) con los volcados de el programa de referencia de _pruebas\talud_052 (§68).

        static string T052(string file) { return Pruebas25(Path.Combine("talud_052", file)); }

        static double D052(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }

        /// <summary>Lo que dibujó el programa de referencia: contactos (POLYLINE 3D de SUP-CONTACTOS), líneas de rotura (SUP-TALUDES) y peines (LINE de SUP-TALUD-PEINES).</summary>
        sealed class Dump052
        {
            public readonly List<List<XYZ>> Contacts = new List<List<XYZ>>();
            public readonly List<XYZ[]> Roturas = new List<XYZ[]>();
            /// <summary>Peines: color (1 = rojo, 4 = cian), x1, y1, x2, y2.</summary>
            public readonly List<double[]> Combs = new List<double[]>();

            /// <summary>Puntos de contacto: los vértices de las polilíneas de contacto y el segundo vértice de cada línea de rotura, sin repetir.</summary>
            public List<XYZ> ContactPoints()
            {
                var res = new List<XYZ>();
                var seen = new HashSet<string>();
                Action<XYZ> add = p => { if (seen.Add(Math.Round(p.X, 3).ToString(CultureInfo.InvariantCulture) + "," + Math.Round(p.Y, 3).ToString(CultureInfo.InvariantCulture))) res.Add(p); };
                foreach (var c in Contacts) foreach (var p in c) add(p);
                foreach (var r in Roturas) add(r[1]);
                return res;
            }
        }

        static Dump052 ReadDump052(string name)
        {
            var d = new Dump052();
            string layer = null; List<XYZ> cur = null;
            foreach (string raw in File.ReadAllLines(T052(name + ".txt")))
            {
                if (raw.StartsWith("POLYLINE|", StringComparison.Ordinal)) { layer = raw.Split('|')[1]; cur = new List<XYZ>(); }
                else if (raw.StartsWith("V ", StringComparison.Ordinal) && cur != null)
                {
                    var f = raw.Split(' ');
                    cur.Add(new XYZ(D052(f[1]), D052(f[2]), D052(f[3])));
                }
                else if (raw == "END" && cur != null)
                {
                    if (layer == "SUP-CONTACTOS") d.Contacts.Add(cur);
                    else if (layer == "SUP-TALUDES" && cur.Count == 2) d.Roturas.Add(cur.ToArray());
                    cur = null;
                }
                else if (raw.StartsWith("LINE|SUP-TALUD-PEINES|", StringComparison.Ordinal))
                {
                    var p = raw.Split('|');
                    var a = p[3].Split(new[] { " -> " }, StringSplitOptions.None);
                    var s = a[0].Split(' '); var e = a[1].Split(' ');
                    d.Combs.Add(new[] { D052(p[2]), D052(s[0]), D052(s[1]), D052(e[0]), D052(e[1]) });
                }
            }
            return d;
        }

        /// <summary>La polilínea abierta de las pruebas t2 a t5 (376 200 / 4 085 540 → 376 200 / 4 085 600 → 376 260 / 4 085 640) a la cota dada.</summary>
        static XYZ[] Open052(double z)
        {
            return new[] { new XYZ(376200, 4085540, z), new XYZ(376200, 4085600, z), new XYZ(376260, 4085640, z) };
        }

        static Bounds2 Area052() { return new Bounds2 { MinX = 376100, MinY = 4085450, MaxX = 376500, MaxY = 4085800 }; }

        /// <summary>Cada punto de contacto de el programa de referencia cae en alguna faceta de los techos (ascendente si está por encima de la cota; descendente si por debajo) con su cota a ≤ tol.</summary>
        static void OnRoofs052(List<XYZ> pts, double cota, IList<OpenSlopeRoof> up, IList<OpenSlopeRoof> down, double tol, string what)
        {
            int checkedPts = 0;
            foreach (var p in pts)
            {
                if (Math.Abs(p.Z - cota) < 1e-6) continue;                    // sobre la propia polilínea
                var roofs = p.Z > cota ? up : down;
                bool ok = false; string seen = "";
                foreach (var r in roofs)
                {
                    double z;
                    if (!r.TryGetZ(p.X, p.Y, 2e-3, out z)) continue;     // los volcados llevan 4 decimales: los puntos sobre el eje caen a ±0,1 mm
                    seen += z.ToString("F4", CultureInfo.InvariantCulture) + " ";
                    if (Math.Abs(z - p.Z) <= tol) ok = true;
                }
                Check(ok, what + ": el punto " + p.X.ToString("F4", CultureInfo.InvariantCulture) + "," + p.Y.ToString("F4", CultureInfo.InvariantCulture) + " z=" + p.Z.ToString("F4", CultureInfo.InvariantCulture) + " no cuadra con el techo (" + seen + ")");
                checkedPts++;
            }
            Check(checkedPts > 0, what + ": ningún punto comprobado");
        }

        static OpenSlopeRoof[] Roofs052(XYZ[] poly, bool rising, double[] slopes, bool left, bool right)
        {
            var l = new List<OpenSlopeRoof>();
            if (left) l.Add(OpenSlopeRoof.Build(poly, true, rising, slopes, Area052()));
            if (right) l.Add(OpenSlopeRoof.Build(poly, false, rising, slopes, Area052()));
            return l.ToArray();
        }

        // ------------------------------------------------------------------ T1: techo de la polilínea abierta

        static void TestOpenRoof052()
        {
            var poly = Open052(580);
            double[] up = { 0.667, 0.667 }, down = { 1.5, 1.5 };
            // t2 y t3: un lado (el izquierdo, hacia el oeste), los dos taludes o solo el ascendente
            OnRoofs052(ReadDump052("t2_abierta_oeste_580").ContactPoints(), 580, Roofs052(poly, true, up, true, false), Roofs052(poly, false, down, true, false), 0.01, "t2");
            OnRoofs052(ReadDump052("t3_abierta_oeste_580_asc").ContactPoints(), 580, Roofs052(poly, true, up, true, false), Roofs052(poly, false, down, true, false), 0.01, "t3");
            // t4: Ambos
            OnRoofs052(ReadDump052("t4_abierta_ambos_580").ContactPoints(), 580, Roofs052(poly, true, up, true, true), Roofs052(poly, false, down, true, true), 0.01, "t4");
            // t5: el tramo diagonal con talud 1,000 en el ascendente (el vertical sigue en 0,667)
            OnRoofs052(ReadDump052("t5_abierta_oeste_tramo_1").ContactPoints(), 580, Roofs052(poly, true, new[] { 0.667, 1.0 }, true, false), Roofs052(poly, false, down, true, false), 0.01, "t5");
        }

        static Tin Terreno052() { return SupFile.Read(T052("Terreno.SUP")); }

        /// <summary>Cada punto de contacto de el programa de referencia tiene un vértice nuestro a ≤ tol (en X, Y y Z).</summary>
        static void HasVertices052(SlopeContactResult r, List<XYZ> want, double cota, double tol, string what)
        {
            var mine = r.Chains.SelectMany(c => c).ToList();
            int n = 0;
            foreach (var p in want)
            {
                if (Math.Abs(p.Z - cota) < 1e-6) continue;
                bool ok = mine.Any(q => Math.Abs(q.X - p.X) <= tol && Math.Abs(q.Y - p.Y) <= tol && Math.Abs(q.Z - p.Z) <= tol);
                Check(ok, what + ": falta el vértice de el programa de referencia " + p.X.ToString("F4", CultureInfo.InvariantCulture) + "," + p.Y.ToString("F4", CultureInfo.InvariantCulture) + "," + p.Z.ToString("F4", CultureInfo.InvariantCulture));
                n++;
            }
            Check(n > 0, what + ": ningún vértice comprobado");
        }

        // ------------------------------------------------------------------ T2: contacto de la polilínea abierta

        static void TestOpenContact052()
        {
            var tin = Terreno052();
            var poly = Open052(580);
            // t2: un lado, los dos taludes: nuestras cadenas incluyen todo lo que dibujó el programa de referencia y además el tramo ascendente que él no dibuja
            var o = new ContactOptions { Points = poly, Closed = false, Side = ContactSide.Left };
            var r = SlopeContact.Calculate(tin, o);
            HasVertices052(r, ReadDump052("t2_abierta_oeste_580").ContactPoints(), 580, 0.01, "t2");
            Check(r.Chains.Count == 1 && r.Chains[0].Count >= 16, "t2: una cadena continua de ≥ 16 vértices (descendente + ascendente); hay " + r.Chains.Count + " con " + string.Join("+", r.Chains.Select(c => c.Count)));
            Check(!r.Closed[0], "t2: la cadena es abierta");
            // t3: solo el ascendente
            r = SlopeContact.Calculate(tin, new ContactOptions { Points = poly, Side = ContactSide.Left, UseFill = false });
            HasVertices052(r, ReadDump052("t3_abierta_oeste_580_asc").ContactPoints(), 580, 0.01, "t3");
            Check(r.Chains.Count == 1, "t3: una cadena; hay " + r.Chains.Count);
            // t4: Ambos
            r = SlopeContact.Calculate(tin, new ContactOptions { Points = poly, Side = ContactSide.Both });
            HasVertices052(r, ReadDump052("t4_abierta_ambos_580").ContactPoints(), 580, 0.01, "t4");
            // t5: tramo diagonal con 1,000 en el ascendente
            r = SlopeContact.Calculate(tin, new ContactOptions { Points = poly, Side = ContactSide.Left, CutSlopes = new[] { 0.667, 1.0 } });
            HasVertices052(r, ReadDump052("t5_abierta_oeste_tramo_1").ContactPoints(), 580, 0.01, "t5");
            // sin cota que corte el terreno: se avisa y no hay cadenas
            r = SlopeContact.Calculate(tin, new ContactOptions { Points = Open052(2000), Side = ContactSide.Left, UseCut = true, UseFill = false });
            Check(r.Chains.Count == 0 && r.Warnings.Count == 1, "sin contacto: aviso y sin cadenas");
        }

        /// <summary>El rectángulo de Explanada1.dwg (cerrado, 4 vértices) a la cota dada.</summary>
        static XYZ[] Closed052(double z)
        {
            return new[]
            {
                new XYZ(376182.886901923, 4085647.550867, z), new XYZ(376193.286260402, 4085511.75062504, z),
                new XYZ(376370.075343356, 4085520.06492584, z), new XYZ(376365.222306914, 4085653.0937342, z)
            };
        }

        // ------------------------------------------------------------------ T3: contacto de la polilínea cerrada, fuera y dentro

        static void TestClosedContact052()
        {
            var tin = Terreno052();
            var poly = Closed052(579.428);
            // t1: hacia fuera, los dos taludes: los 83 vértices de contacto de el programa de referencia
            var d1 = ReadDump052("t1_cerrada_ambos");
            var r = SlopeContact.Calculate(tin, new ContactOptions { Points = poly, Closed = true, Side = ContactSide.Outside });
            HasVertices052(r, d1.ContactPoints(), 579.428, 0.01, "t1");
            int mine = r.Chains.Sum(c => c.Count), theirs = d1.Contacts.Sum(c => c.Count);
            // el programa de referencia dibuja dos polilíneas que comparten sus dos puntos de unión; nosotros, un solo anillo continuo (D-2): 2 vértices menos
            Check(r.Chains.Count == 1 && r.Closed[0] && mine == theirs - 2, "t1: un anillo de " + mine + " vértices (el programa de referencia: " + theirs + " en dos polilíneas con 2 puntos comunes); hay " + string.Join("+", r.Chains.Select(c => c.Count)));
            // solo el ascendente o solo el descendente: son partes del anterior
            var up = SlopeContact.Calculate(tin, new ContactOptions { Points = poly, Closed = true, Side = ContactSide.Outside, UseFill = false });
            var down = SlopeContact.Calculate(tin, new ContactOptions { Points = poly, Closed = true, Side = ContactSide.Outside, UseCut = false });
            Check(up.Chains.SelectMany(c => c).All(p => p.Z >= 579.428 - 1e-6) && down.Chains.SelectMany(c => c).All(p => p.Z <= 579.428 + 1e-6), "los modos ascendente y descendente quedan a un lado de la cota");
            Check(up.Chains.Sum(c => c.Count) + down.Chains.Sum(c => c.Count) >= mine, "ascendente + descendente cubren todo el contacto");
            // t8: hacia dentro
            var d8 = ReadDump052("t8_cerrada_interior_579428");
            r = SlopeContact.Calculate(tin, new ContactOptions { Points = poly, Closed = true, Side = ContactSide.Inside });
            HasVertices052(r, d8.ContactPoints(), 579.428, 0.01, "t8");
            mine = r.Chains.Sum(c => c.Count); theirs = d8.Contacts.Sum(c => c.Count);
            Check(r.Chains.Count == 1 && r.Closed[0] && mine == theirs, "t8: un anillo de " + mine + " vértices (el programa de referencia: " + theirs + "); hay " + string.Join("+", r.Chains.Select(c => c.Count)));
        }

        // ------------------------------------------------------------------ T4: líneas de rotura

        /// <summary>Las líneas de rotura de el programa de referencia: mismo número y mismos extremos (origen en la polilínea y vértice de contacto) a ≤ tol.</summary>
        static void SameRoturas052(SlopeContactResult r, Dump052 d, double tol, string what, int extra = 0)
        {
            var theirs = d.ContactPoints();
            var extras = r.Roturas.Where(m => !theirs.Any(p => Math.Abs(p.X - m[1].X) <= 0.01 && Math.Abs(p.Y - m[1].Y) <= 0.01)).Select(m => m[1].X.ToString("F4", CultureInfo.InvariantCulture) + "," + m[1].Y.ToString("F4", CultureInfo.InvariantCulture) + "," + m[1].Z.ToString("F3", CultureInfo.InvariantCulture)).ToList();
            Check(r.Roturas.Count >= d.Roturas.Count && r.Roturas.Count <= d.Roturas.Count + extra, what + ": " + r.Roturas.Count + " líneas de rotura y el programa de referencia dibuja " + d.Roturas.Count + " (nuestras sin la de el programa de referencia: " + string.Join(" | ", extras) + ")");
            foreach (var w in d.Roturas)
            {
                bool ok = r.Roturas.Any(m => Math.Abs(m[0].X - w[0].X) <= tol && Math.Abs(m[0].Y - w[0].Y) <= tol && Math.Abs(m[0].Z - w[0].Z) <= tol
                                          && Math.Abs(m[1].X - w[1].X) <= tol && Math.Abs(m[1].Y - w[1].Y) <= tol && Math.Abs(m[1].Z - w[1].Z) <= tol);
                var near = r.Roturas.Where(m => Math.Abs(m[1].X - w[1].X) <= 0.01 && Math.Abs(m[1].Y - w[1].Y) <= 0.01).Select(m => m[0].X.ToString("F3", CultureInfo.InvariantCulture) + "," + m[0].Y.ToString("F3", CultureInfo.InvariantCulture) + "," + m[0].Z.ToString("F3", CultureInfo.InvariantCulture) + " → " + m[1].X.ToString("F3", CultureInfo.InvariantCulture) + "," + m[1].Y.ToString("F3", CultureInfo.InvariantCulture) + "," + m[1].Z.ToString("F3", CultureInfo.InvariantCulture)).ToList();
                Check(ok, what + " (nuestras al mismo vértice: " + string.Join(" | ", near) + "): falta la línea de rotura " + w[0].X.ToString("F3", CultureInfo.InvariantCulture) + "," + w[0].Y.ToString("F3", CultureInfo.InvariantCulture) + " → " + w[1].X.ToString("F3", CultureInfo.InvariantCulture) + "," + w[1].Y.ToString("F3", CultureInfo.InvariantCulture));
            }
        }

        static void TestRoturas052()
        {
            var tin = Terreno052();
            var closed = Closed052(579.428); var open = Open052(580);
            SameRoturas052(SlopeContact.Calculate(tin, new ContactOptions { Points = closed, Closed = true, Side = ContactSide.Outside }), ReadDump052("t1_cerrada_ambos"), 0.01, "t1");
            // hacia dentro nuestro contacto lleva 2 vértices más (los kinks del contacto sobre dos ingletes), cada uno con su línea
            SameRoturas052(SlopeContact.Calculate(tin, new ContactOptions { Points = closed, Closed = true, Side = ContactSide.Inside }), ReadDump052("t8_cerrada_interior_579428"), 0.01, "t8", 2);
            // abiertas: el programa de referencia dibuja las líneas de todas las cadenas aunque no dibuje todas las polilíneas; en el abanico del tapón nosotros añadimos
            // algún vértice más (los cruces con las aristas del TIN que el programa de referencia no pone) y cada uno lleva su línea
            SameRoturas052(SlopeContact.Calculate(tin, new ContactOptions { Points = open, Side = ContactSide.Left }), ReadDump052("t2_abierta_oeste_580"), 0.01, "t2", 4);
            SameRoturas052(SlopeContact.Calculate(tin, new ContactOptions { Points = open, Side = ContactSide.Left, UseFill = false }), ReadDump052("t3_abierta_oeste_580_asc"), 0.01, "t3", 4);
            SameRoturas052(SlopeContact.Calculate(tin, new ContactOptions { Points = open, Side = ContactSide.Both }), ReadDump052("t4_abierta_ambos_580"), 0.01, "t4", 6);
            SameRoturas052(SlopeContact.Calculate(tin, new ContactOptions { Points = open, Side = ContactSide.Left, CutSlopes = new[] { 0.667, 1.0 } }), ReadDump052("t5_abierta_oeste_tramo_1"), 0.01, "t5", 4);
        }

        // ------------------------------------------------------------------ T5: peines

        static double DistToChains052(SlopeContactResult r, double x, double y)
        {
            double best = double.MaxValue;
            foreach (var c in r.Chains)
                for (int i = 0; i + 1 < c.Count; i++)
                {
                    double dx = c[i + 1].X - c[i].X, dy = c[i + 1].Y - c[i].Y, l2 = dx * dx + dy * dy;
                    double t = l2 > 0 ? Math.Max(0, Math.Min(1, ((x - c[i].X) * dx + (y - c[i].Y) * dy) / l2)) : 0;
                    double qx = c[i].X + t * dx - x, qy = c[i].Y + t * dy - y;
                    best = Math.Min(best, Math.Sqrt(qx * qx + qy * qy));
                }
            return best;
        }

        /// <summary>Los peines siguen la regla de el programa de referencia: ~1 trazo por metro de polilínea y lado, el largo llega al contacto y los cortos miden 1/3 (corta/larga).</summary>
        static void CheckCombs052(SlopeContactResult r, Dump052 d, ContactOptions o, string what, double countTol)
        {
            var combs = SlopeCombs.Build(r, o, new CombOptions());
            int red = combs.Count(c => c.Rising), cyan = combs.Count(c => !c.Rising);
            int wantRed = d.Combs.Count(c => c[0] == 1), wantCyan = d.Combs.Count(c => c[0] == 4);
            Check(Math.Abs(red - wantRed) <= Math.Max(3, countTol * wantRed), what + ": " + red + " peines rojos y el programa de referencia dibuja " + wantRed);
            Check(Math.Abs(cyan - wantCyan) <= Math.Max(3, countTol * wantCyan), what + ": " + cyan + " peines cian y el programa de referencia dibuja " + wantCyan);
            // el trazo largo termina en el contacto; el corto mide un tercio del largo de su sitio
            int longs = 0, shorts = 0;
            for (int i = 0; i < combs.Count; i++)
            {
                var c = combs[i];
                if (!c.IsLong) continue;
                longs++;
                Check(DistToChains052(r, c.X2, c.Y2) <= 0.01, what + ": el trazo largo en " + c.X1.ToString("F2", CultureInfo.InvariantCulture) + "," + c.Y1.ToString("F2", CultureInfo.InvariantCulture) + " no termina en el contacto");
            }
            foreach (var c in combs)
            {
                if (c.IsLong || c.Length < 1e-9) continue;
                shorts++;
                Check(Math.Abs(c.Length - c.FullLength / 3) <= 1e-6, what + ": un corto no mide 1/3 de la distancia al contacto");
            }
            Check(longs > 0 && shorts >= 2 * longs, what + ": " + longs + " largos y " + shorts + " cortos");
            // los extremos de los largos de el programa de referencia están sobre nuestro contacto (nuestro contacto incluye el suyo)
            int onContact = d.Combs.Count(c => DistToChains052(r, c[3], c[4]) <= 0.02 || DistToChains052(r, c[1], c[2]) <= 0.02);
            Check(onContact >= 0.2 * d.Combs.Count, what + ": solo " + onContact + " de " + d.Combs.Count + " trazos de el programa de referencia acaban en nuestro contacto");
        }

        static void TestCombs052()
        {
            var tin = Terreno052();
            var closed = Closed052(579.428); var open = Open052(580);
            var o1 = new ContactOptions { Points = closed, Closed = true, Side = ContactSide.Outside };
            CheckCombs052(SlopeContact.Calculate(tin, o1), ReadDump052("t1_cerrada_ambos"), o1, "t1", 0.03);
            var o8 = new ContactOptions { Points = closed, Closed = true, Side = ContactSide.Inside };
            CheckCombs052(SlopeContact.Calculate(tin, o8), ReadDump052("t8_cerrada_interior_579428"), o8, "t8", 0.06);   // hacia dentro el programa de referencia deja ~4 % de trazos sin dibujar (esquinas)
            var o2 = new ContactOptions { Points = open, Side = ContactSide.Left };
            CheckCombs052(SlopeContact.Calculate(tin, o2), ReadDump052("t2_abierta_oeste_580"), o2, "t2", 0.05);
            // talud descendente desactivado: no se dibuja nada de ese lado (D-3)
            var o3 = new ContactOptions { Points = open, Side = ContactSide.Left, UseFill = false };
            var combs = SlopeCombs.Build(SlopeContact.Calculate(tin, o3), o3, new CombOptions());
            Check(combs.Count > 0 && combs.All(c => c.Rising), "t3: sin descendente solo hay peines ascendentes (" + combs.Count + ")");
        }

        // ------------------------------------------------------------------ T6: redondeo y cota variable

        static void TestRoundVariable052()
        {
            var tin = Terreno052();
            // t6: polilínea 3D con cotas 570, 580 y 590 (cota «Variable»), los dos taludes y todos los vértices redondeados
            var p3 = new[] { new XYZ(376200, 4085540, 570), new XYZ(376200, 4085600, 580), new XYZ(376260, 4085640, 590) };
            var all = new[] { true, true, true };
            var pts = ReadDump052("t6_3d_variable_redondear").ContactPoints();
            double[] up = { 0.667, 0.667 }, down = { 1.5, 1.5 };
            var roofs = new List<OpenSlopeRoof>
            {
                OpenSlopeRoof.Build(p3, true, true, up, tin.Bounds, all), OpenSlopeRoof.Build(p3, false, true, up, tin.Bounds, all),
                OpenSlopeRoof.Build(p3, true, false, down, tin.Bounds, all), OpenSlopeRoof.Build(p3, false, false, down, tin.Bounds, all)
            };
            int on = 0, near = 0;
            foreach (var p in pts)
            {
                if (Math.Abs(p.X - 376200) < 1e-6 && (Math.Abs(p.Y - 4085540) < 1e-6 || Math.Abs(p.Y - 4085600) < 1e-6)) continue;
                bool ok = false;
                foreach (var r in roofs)
                {
                    double z;
                    if (r.TryGetZ(p.X, p.Y, 2e-3, out z) && Math.Abs(z - p.Z) <= 0.05) { ok = true; break; }
                }
                if (ok) on++; else near++;
            }
            Check(on > 0 && near <= 0.1 * (on + near), "t6: " + on + " puntos de contacto de el programa de referencia sobre nuestro techo (≤ 0,05 m) y " + near + " fuera");
            // el contacto redondeado pasa por los puntos de el programa de referencia (a ≤ 0,05 m) y la superficie no cambia
            var r6 = SlopeContact.Calculate(tin, new ContactOptions { Points = p3, Side = ContactSide.Left, Round = all });
            int hit = pts.Count(p => DistToChains052(r6, p.X, p.Y) <= 0.05);
            Check(hit >= 0.8 * pts.Count, "t6: " + hit + " de " + pts.Count + " puntos de el programa de referencia sobre nuestro contacto (≤ 0,05 m)");
            // t6 con redondeo: la cadena gana vértices respecto de la misma sin redondear
            var plain = SlopeContact.Calculate(tin, new ContactOptions { Points = p3, Side = ContactSide.Left });
            Check(r6.Chains.Sum(c => c.Count) > plain.Chains.Sum(c => c.Count), "t6: el redondeo añade vértices (" + r6.Chains.Sum(c => c.Count) + " frente a " + plain.Chains.Sum(c => c.Count) + ")");
            // cota variable: el contacto queda a la cota del terreno en cada vértice y la rotura parte de la cota de la polilínea
            Check(plain.Roturas.Count > 0 && plain.Roturas.Any(l => l[0].Z > 571 && l[0].Z < 589), "cota variable: las líneas de rotura parten de cotas distintas a lo largo de la polilínea");
            // t7: cota 1000, solo descendente: el talud no alcanza el terreno dentro de la superficie
            var r7 = SlopeContact.Calculate(tin, new ContactOptions { Points = Open052(1000), Side = ContactSide.Left, UseCut = false });
            Check(r7.Chains.Count == 0 && r7.Warnings.Count == 1, "t7: aviso y sin contacto cuando el talud no alcanza el terreno");
            var d7 = ReadDump052("t7_3d_cota1000_desc");
            int ok7 = 0;
            var roof7 = OpenSlopeRoof.Build(Open052(1000), true, false, down, tin.Bounds, all);   // t7 tenía «Redondear esquinas» marcado: los extremos son conos
            foreach (var p in d7.ContactPoints())
            {
                double z;
                if (roof7.TryGetZ(p.X, p.Y, 2e-3, out z) && Math.Abs(z - p.Z) <= 0.2) ok7++;      // cono a 5°: el error de la cota crece con la distancia (≈ 0,1 % de r/talud: 0,13 m a 200 m)
            }
            Check(ok7 >= 0.95 * d7.ContactPoints().Count, "t7: " + ok7 + " de " + d7.ContactPoints().Count + " puntos de el programa de referencia sobre nuestro techo descendente");
        }

        // ------------------------------------------------------------------ casos límite y rendimiento

        static void TestLimits052()
        {
            // terreno plano inclinado: z = 100 + 0,1·x
            var tin = GridTin(0, 0, 101, 101, 2, (x, y) => 100 + 0.1 * x);
            // sin superficie o sin polilínea: error claro
            try { SlopeContact.Calculate(null, new ContactOptions { Points = Open052(0) }); Check(false, "sin superficie debía fallar"); }
            catch (SurfaceException) { }
            try { SlopeContact.Calculate(tin, new ContactOptions { Points = new[] { new XYZ(10, 10, 100) } }); Check(false, "con un solo vértice debía fallar"); }
            catch (SurfaceException) { }
            try { SlopeContact.Calculate(tin, new ContactOptions { Points = Open052(0), UseCut = false, UseFill = false }); Check(false, "sin ningún talud debía fallar"); }
            catch (SurfaceException) { }
            // polilínea de un solo tramo, a la cota del terreno en su punto medio, un lado: contacto que cruza el terreno inclinado
            var one = new[] { new XYZ(100, 100, 120), new XYZ(100, 140, 120) };          // el terreno vale 110 en x = 100: la polilínea queda 10 m por encima
            var r = SlopeContact.Calculate(tin, new ContactOptions { Points = one, Side = ContactSide.Left });
            Check(r.Chains.Count >= 1, "un tramo: hay contacto");
            foreach (var p in r.Chains.SelectMany(c => c))
                Check(Math.Abs(p.Z - (100 + 0.1 * p.X)) <= 1e-6, "el contacto está a la cota del terreno: " + p.X + "," + p.Y + "," + p.Z);
            // la superficie no cambia
            Check(tin.TryGetZ(100, 100, out double zz) && Math.Abs(zz - 110) < 1e-9, "la superficie sigue igual");
            // polilínea fuera de la superficie: aviso y sin contacto
            r = SlopeContact.Calculate(tin, new ContactOptions { Points = new[] { new XYZ(5000, 5000, 110), new XYZ(5000, 5040, 110) }, Side = ContactSide.Left });
            Check(r.Chains.Count == 0 && r.Warnings.Count == 1, "fuera de la superficie: aviso y sin contacto");
            // cerrada hacia fuera con las dos opciones de un lado inadecuado
            try { SlopeContact.Calculate(tin, new ContactOptions { Points = one, Side = ContactSide.Outside }); Check(false, "una abierta no admite fuera/dentro"); }
            catch (SurfaceException) { }
        }

        static void TestSpeed052()
        {
            // 100 vértices sobre un TIN de ~100 000 triángulos en ≤ 5 s (RNF-2)
            var tin = GridTin(0, 0, 226, 226, 4, (x, y) => 200 + 30 * Math.Sin(x / 80.0) * Math.Cos(y / 60.0));
            var pts = new List<XYZ>();
            for (int i = 0; i < 100; i++)
            {
                double a = 2 * Math.PI * i / 100;
                pts.Add(new XYZ(450 + 150 * Math.Cos(a), 450 + 150 * Math.Sin(a), 200));
            }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = SlopeContact.Calculate(tin, new ContactOptions { Points = pts, Closed = true, Side = ContactSide.Outside });
            var lines = r.Roturas.Count;
            var combs = SlopeCombs.Build(r, new ContactOptions { Points = pts, Closed = true, Side = ContactSide.Outside }, new CombOptions());
            sw.Stop();
            Check(tin.TriangleCount > 90000, "TIN de " + tin.TriangleCount + " triángulos");
            Check(r.Chains.Count > 0 && lines > 100 && combs.Count > 500, "hay contacto: " + r.Chains.Count + " cadenas, " + lines + " líneas, " + combs.Count + " peines");
            Check(sw.Elapsed.TotalSeconds <= 5, "contacto, líneas y peines en " + sw.Elapsed.TotalSeconds.ToString("F2", CultureInfo.InvariantCulture) + " s (≤ 5 s); " + r.Chains.Count + " cadenas, " + lines + " líneas, " + combs.Count + " peines");
        }
    }
}
