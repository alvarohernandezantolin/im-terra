using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    partial class Program
    {
        // Pruebas de la spec 057 (Alineaciones ▸ Edición y agrupación) con los oráculos de el programa de referencia (§73 de Funciones_probadas.md;
        // geometría de entrada de _pruebas\alineaciones_057\volcado.txt).

        static readonly double Tan8 = Math.Tan(Math.PI / 8); // deflexión de 50 gon: T = R·tan(θ/2)

        /// <summary>Grupo recta-curva-recta de los vértices de §72/§73: L1 al este desde 420000 hasta el vértice 420100 a la altura Y, curva a
        /// izquierdas de radio R y L2 a 50 gon hasta (420170,7107, Y + 70,7107); PK desde 0.</summary>
        static TraceGroup Vertex057(double y, double r)
        {
            double t = r * Tan8;
            var g = new TraceGroup();
            var l1 = TraceElement.NewLine(420000, y, 100, 100 - t);
            double x1, y1; l1.EndPoint(out x1, out y1);
            var arc = TraceElement.NewArc(x1, y1, 100, -r, r * Math.PI / 4);
            double x2, y2; arc.EndPoint(out x2, out y2);
            var l2 = TraceElement.NewLine(x2, y2, 50, 100 - t);
            g.Elements.AddRange(new[] { l1, arc, l2 });
            g.Renumber(0);
            return g;
        }

        static void Center057(TraceElement e, double cx, double cy, string what) { double x, y; e.Center(out x, out y); Pt056(x, y, cx, cy, what); }

        static void TestSplitJoin057()
        {
            // A: grupo 1715-1717 (R 52,2625185821158), partir la curva en PK 98,876 sin partir la agrupación → 4 elementos
            var g = Vertex057(4169400, 52.2625185821158);
            Near056(g.Elements[1].Pk, 78.3521559991641, 1e-6, "PK de la curva 1716");
            Near056(g.Elements[2].Pk, 119.399042108083, 1e-6, "PK de la recta 1717");
            var ed = TraceGroupOps.SplitGroup(g, 1, 98.876 - g.Elements[1].Pk, false);
            Check(ed.Elements.Count == 4 && ed.Breaks.Count == 0, "partir sin S: 4 elementos en un grupo");
            Check(ed.Source.SequenceEqual(new[] { 0, 1, -1, 2 }), "partir: se conserva el original como primera parte");
            Near056(ed.Elements[2].Pk, 98.876, 1e-6, "PK de la segunda mitad");
            Center057(ed.Elements[1], 420078.3522, 4169452.2625, "centro de la primera mitad");
            Center057(ed.Elements[2], 420078.3522, 4169452.2625, "centro de la segunda mitad");
            // a1 = 5,105096 rad del ARC 1E3B: el final de la primera mitad
            End056(ed.Elements[1], 420078.3522 + 52.2625 * Math.Cos(5.105096), 4169452.2625 + 52.2625 * Math.Sin(5.105096), "corte");
            Continuous056(ed.Elements, "partir");
            // B: con S (partir agrupación), el segundo grupo conserva su PK
            var eds = TraceGroupOps.SplitGroup(g, 1, 98.876 - g.Elements[1].Pk, true);
            Check(eds.Breaks.SetEquals(new[] { 2 }), "partir con S: corte de la cadena en el elemento 2");
            Near056(eds.Elements[2].Pk, 98.876, 1e-6, "partir con S: PK conservado");
            Near056(eds.Elements[3].Pk, 119.399042108083, 1e-6, "partir con S: PK de la recta");
            // C: unir de vuelta → «Dos curvas unidas»
            string msg;
            var j = TraceGroupOps.Join(ed.Elements[1], ed.Elements[2], out msg);
            Check(msg == "Dos curvas unidas", "mensaje de unir: " + msg);
            Near056(j.Length, g.Elements[1].Length, 1e-6, "unir: longitud");
            Near056(j.Radius, g.Elements[1].Radius, 1e-9, "unir: radio");
            Near056(j.Pk, g.Elements[1].Pk, 1e-9, "unir: PK de la primera");
            // también en el orden contrario de designación
            j = TraceGroupOps.Join(ed.Elements[2], ed.Elements[1], out msg);
            Near056(j.Length, g.Elements[1].Length, 1e-6, "unir al revés");
            // rectas
            var la = TraceElement.NewLine(0, 0, 100, 10); var lb = TraceElement.NewLine(10, 0, 100, 5);
            Near056(TraceGroupOps.Join(la, lb, out msg).Length, 15, 1e-9, "unir rectas"); Check(msg == "Dos rectas unidas", msg);
            // errores [MSG 10]
            Throws056(() => TraceGroupOps.Join(la, la, out msg), "el mismo elemento", "Ambos elementos deben ser distintos");
            Throws056(() => TraceGroupOps.Join(g.Elements[0], g.Elements[1], out msg), "distinto tipo", "Ambos elementos deben ser del mismo tipo");
            Throws056(() => TraceGroupOps.Join(la, TraceElement.NewLine(20, 0, 100, 5), out msg), "separados", "Los elementos no tienen un punto en comun.");
            Throws056(() => TraceGroupOps.Join(la, TraceElement.NewLine(10, 0, 110, 5), out msg), "azimuts", "Los azimuts no son iguales");
            // clotoide R1↔R2 partida y unida
            var k = TraceElement.NewClothoid(1000, 1000, 30, 100, 50, 70);
            TraceElement k1, k2;
            TraceGroupOps.Split(k, 20, out k1, out k2);
            Check(k1.Kind == TraceKind.Clothoid && k2.Kind == TraceKind.Clothoid, "la clotoide da dos clotoides");
            Near056(k1.Re, 100, 1e-9, "Re de la primera"); Near056(k2.Rs, 50, 1e-9, "Rs de la segunda");
            Near056(k1.Rs, k2.Re, 1e-9, "radio intermedio"); Near056(k1.A, 70, 1e-12, "A"); Near056(k1.Length, 20, 1e-9, "L1"); Near056(k2.Length, k.Length - 20, 1e-9, "L2");
            Continuous056(new[] { k1, k2 }, "clotoide partida");
            double xe, ye, xk, yk; k2.EndPoint(out xe, out ye); k.EndPoint(out xk, out yk);
            Pt056(xe, ye, xk, yk, "final de la clotoide partida", 1e-6);
            var kj = TraceGroupOps.Join(k1, k2, out msg);
            Near056(kj.Length, k.Length, 1e-9, "clotoides unidas"); Check(msg == "Dos clotoides unidas", msg);
            Throws056(() => TraceGroupOps.Split(la, 0.0005, out k1, out k2), "corte en el extremo");
            Throws056(() => TraceGroupOps.Split(la, 12, out k1, out k2), "corte fuera");
            // por punto: la proyección sobre el elemento
            Near056(TraceGroupOps.Project(g.Elements[1], 420078.3522 + 60 * Math.Cos(5.105096), 4169452.2625 + 60 * Math.Sin(5.105096)), 98.876 - g.Elements[1].Pk, 1e-3, "proyección sobre la curva");
        }

        static void TestChain057()
        {
            // D/E: 171F, 1720 y 1721 desagrupados (PK 0), dados en desorden (1721, 171F, 1720), origen en el final de 1721 y PK 1000
            double r = 27.20776542595 / Tan8;
            var d = Vertex057(4169800, r);
            var loose = new List<TraceElement> { d.Elements[2].Clone(), d.Elements[0].Clone(), d.Elements[1].Clone() };
            foreach (var e in loose) e.Pk = 0;
            var c = TraceGroupOps.Chain(loose, 420170.7107, 4169870.7107, 1000);
            Check(c.Group.Elements.Count == 3 && c.Rejected.Count == 0, "agrupar: 3 elementos agrupados");
            Check(c.Source.SequenceEqual(new[] { 0, 2, 1 }), "agrupar: orden 1721, 1720, 171F (" + string.Join(",", c.Source) + ")");
            Check(c.Inverted.All(b => b), "agrupar: se invierten los tres");
            Near056(c.Group.Elements[0].Pk, 1000, 1e-9, "PK 1000");
            Near056(c.Group.Elements[1].Pk, 1072.79223457405, 1e-6, "PK 1072,792");
            Near056(c.Group.Elements[2].Pk, 1124.3813924511, 1e-6, "PK 1124,381");
            Near056(c.Group.Length, 197.174, 1e-3, "longitud total");
            Pt056(c.Group.Elements[0].X, c.Group.Elements[0].Y, 420170.7107, 4169870.7107, "origen del grupo");
            NearGon056(c.Group.Elements[0].Azimuth, 250, "azimut inicial");
            Check(c.Group.Elements[1].Radius > 0, "la curva invertida gira a derechas");
            Check(TraceGroup.Continuity(c.Group.Elements).Count == 0, "agrupar: continuo");
            Check(TraceGroupOps.ChainMessage(c) == "3 Elementos agrupados\nLongitud total 197.174", TraceGroupOps.ChainMessage(c));
            // dos curvas que no se tocan: solo la que sale del origen, y el motivo de la otra (D-10)
            var a1 = TraceElement.NewArc(0, 0, 0, 50, 50 * Math.PI);
            var a2 = TraceElement.NewArc(500, 0, 0, 50, 50 * Math.PI);
            var c2 = TraceGroupOps.Chain(new[] { a1, a2 }, 0, 0, 0);
            Check(c2.Group.Elements.Count == 1 && c2.Rejected.Count == 1 && c2.Rejected[0].Index == 1, "agrupar: una de dos");
            Check(c2.Rejected[0].Message == "Hay elementos que no son conecutivos", c2.Rejected[0].Message);
            Near056(c2.Group.Length, 157.080, 1e-3, "longitud de una curva");
            // azimut no tangente y curvatura discontinua
            var l = TraceElement.NewLine(0, 0, 100, 10);
            var c3 = TraceGroupOps.Chain(new[] { l, TraceElement.NewLine(10, 0, 120, 10) }, 0, 0, 0);
            Check(c3.Rejected.Count == 1 && c3.Rejected[0].Message == "Hay elementos con azimuts no tangenciados", "azimut no tangente");
            var cl = TraceElement.NewClothoid(10, 0, 100, 0, 100, 50);
            double cx, cy; cl.EndPoint(out cx, out cy);
            var c4 = TraceGroupOps.Chain(new[] { l, cl, TraceElement.NewArc(cx, cy, cl.EndAzimuth, 80, 20) }, 0, 0, 0);
            Check(c4.Group.Elements.Count == 2 && c4.Rejected.Count == 1 && c4.Rejected[0].Message.StartsWith("No hay continuidad en la curvatura"), "curvatura discontinua");
            // dos posibles en la misma posición
            var c5 = TraceGroupOps.Chain(new[] { l, TraceElement.NewLine(10, 0, 100, 5), TraceElement.NewLine(10, 0, 100, 8) }, 0, 0, 0);
            Check(c5.Warnings.Any(w => w == "ATENCION: Hay 2 posibles elementos en la posición 2"), "aviso de dos posibles: " + string.Join("|", c5.Warnings));
            // un solo elemento: grupo de uno
            Check(TraceGroupOps.Chain(new[] { l }, 10, 0, 5).Group.Elements.Count == 1, "grupo de uno");
        }

        static void TestTransform057()
        {
            // F: copiar total 170B-170D a 420000, 4168900: traslación, sin giro, con los mismos PK
            var g = Vertex057(4169000, 50);
            var copy = TraceGroupOps.CopyRange(g, 0, 2);
            TraceGroupOps.Translate(copy, 420000 - copy[0].X, 4168900 - copy[0].Y);
            Center057(copy[1], 420079.2893, 4168950, "copia: centro");
            End056(copy[2], 420170.7107, 4168970.7107, "copia: final");
            Near056(copy[2].Pk, g.Elements[2].Pk, 1e-9, "copia: PK");
            Pt056(g.Elements[0].X, g.Elements[0].Y, 420000, 4169000, "el original no cambia");
            // copia parcial (L): el tramo entre dos elementos, con sus PK
            var part = TraceGroupOps.CopyRange(g, 2, 1);
            Check(part.Count == 2 && part[0].Kind == TraceKind.Arc && Math.Abs(part[0].Pk - g.Elements[1].Pk) < 1e-9, "copia parcial");
            // H: desplazar 1E3E-1E3F a 420000, 4169550
            var h = new List<TraceElement> { TraceElement.NewLine(420000, 4169600, 100, 75.0000000075088) };
            double x, y; h[0].EndPoint(out x, out y);
            h.Add(TraceElement.NewArc(x, y, 100, -60.3553390418207, 23.6999999924912));
            TraceGroupOps.Translate(h, 420000 - h[0].X, 4169550 - h[0].Y);
            Center057(h[1], 420075, 4169610.3553, "desplazar: centro");
            // I: girar a azimut 50 (absoluto) alrededor del origen
            TraceGroupOps.RotateTo(h, 50);
            End056(h[0], 420053.033, 4169603.033, "girar: final de la recta");
            Center057(h[1], 420010.3553, 4169645.7107, "girar: centro de la curva");
            NearGon056(h[0].Azimuth, 50, "girar: azimut");
            Continuous056(h, "girar");
        }

        static void TestAdaptConnect057()
        {
            // K: adaptar a rectas el grupo 1724-1726 (R 135,327)
            var g = Vertex057(4170000, 135.327);
            var ed = TraceGroupOps.AdaptToLines(g, 0, 2);
            Check(ed.Elements.Count == 2 && ed.Source.SequenceEqual(new[] { 0, 2 }), "adaptar: dos rectas");
            End056(ed.Elements[0], 420100, 4170000, "adaptar: vértice");
            Pt056(ed.Elements[1].X, ed.Elements[1].Y, 420100, 4170000, "adaptar: inicio de la segunda");
            End056(ed.Elements[1], 420170.7107, 4170070.7107, "adaptar: final");
            Near056(ed.Elements[0].Pk, 0, 1e-9, "PK 0"); Near056(ed.Elements[1].Pk, 100, 1e-6, "PK 100");
            Throws056(() => TraceGroupOps.AdaptToLines(g, 0, 1), "adaptar con una curva");
            var par = new TraceGroup(); par.Elements.Add(TraceElement.NewLine(0, 0, 100, 10)); par.Elements.Add(TraceElement.NewArc(10, 0, 100, 50, 50 * Math.PI));
            double px, py; par.Elements[1].EndPoint(out px, out py); par.Elements.Add(TraceElement.NewLine(px, py, 300, 10)); par.Renumber(0);
            Throws056(() => TraceGroupOps.AdaptToLines(par, 0, 2), "rectas paralelas");
            // J: conectar la curva suelta 1E39 (designada cerca de su final) al final de la recta 1DE6
            var arc = TraceBuild.FromCenter(420650, 4173050, 420650, 4173000, 50, false, Math.PI / 2);
            var dest = TraceElement.NewLine(420300, 4173000, 50, 100);
            var con = TraceGroupOps.Connect(new[] { arc }, true, dest, true);
            Check(con.Count == 1 && con[0].Radius > 0, "conectar: curva invertida (a derechas)");
            Pt056(con[0].X, con[0].Y, 420370.7107, 4173070.7107, "conectar: inicio en el final del destino");
            NearGon056(con[0].Azimuth, 50, "conectar: tangente");
            Center057(con[0], 420406.066, 4173035.3553, "conectar: centro");
            Near056(con[0].Length, 50 * Math.PI / 2, 1e-9, "conectar: longitud");
            // al inicio del destino: el final del elemento llega al inicio del destino
            var con2 = TraceGroupOps.Connect(new[] { arc }, false, dest, false);
            End056(con2[0], 420300, 4173000, "conectar al inicio");
            NearGon056(con2[0].EndAzimuth, 50, "conectar al inicio: tangente");
        }

        static void TestGroupEdit057()
        {
            var g = Vertex057(4169000, 50);
            int l1, l2;
            Check(TraceGroupOps.IsVertex(g, 1, out l1, out l2) && l1 == 0 && l2 == 2, "la curva es un vértice entre rectas");
            Check(!TraceGroupOps.IsVertex(g, 0, out l1, out l2), "una recta no es un vértice");
            // Edición de Curva: R −60 → L 47,124 (se conserva el ángulo); rectas recortadas
            var ed = TraceGroupOps.EditVertex(g, 1, 0, 60, 0);
            Check(ed.Elements.Count == 3 && ed.Source.SequenceEqual(new[] { 0, 1, 2 }), "vértice R 60: tres elementos conservados");
            Near056(ed.Elements[1].Length, 47.124, 1e-3, "L de la curva R 60");
            Near056(ed.Elements[1].Radius, -60, 1e-9, "radio con signo");
            End056(ed.Elements[0], 420100 - 60 * Tan8, 4169000, "recta 1 recortada");
            End056(ed.Elements[2], 420170.7107, 4169070.7107, "la recta 2 conserva su final");
            Continuous056(ed.Elements, "vértice R 60");
            Near056(ed.Elements[2].Pk, ed.Elements[0].Length + ed.Elements[1].Length, 1e-9, "PK renumerado");
            // C-C-C asimétrico (D-4): A1 40, A2 0 → clotoide L 26,667, curva y recta, continuo
            var ed2 = TraceGroupOps.EditVertex(g, 1, 40, 60, 0);
            Check(ed2.Elements.Count == 4 && ed2.Source.SequenceEqual(new[] { 0, -1, 1, 2 }), "asimétrico: se crea la clotoide (" + string.Join(",", ed2.Source) + ")");
            Near056(ed2.Elements[1].Length, 26.667, 1e-3, "L de la clotoide A 40");
            Continuous056(ed2.Elements, "C-C-C asimétrico");
            End056(ed2.Elements[3], 420170.7107, 4169070.7107, "asimétrico: final");
            // y quitar de nuevo la clotoide: se borra (fuente −)
            var back = new TraceGroup(); back.Elements.AddRange(ed2.Elements);
            var ed3 = TraceGroupOps.EditVertex(back, 2, 0, 50, 0);
            Check(ed3.Elements.Count == 3 && ed3.Source.SequenceEqual(new[] { 0, 2, 3 }), "sin clotoide: se quita");
            End056(ed3.Elements[0], 420079.2893, 4169000, "vuelta a R 50");
            // editar un elemento: los siguientes se mueven sin deformarse
            var ed4 = TraceGroupOps.EditElement(g, 0, TraceElement.NewLine(420000, 4169000, 100, 70));
            Continuous056(ed4.Elements, "editar la recta 1");
            Near056(ed4.Elements[1].Radius, -50, 1e-12, "la curva conserva su radio");
            Near056(ed4.Elements[1].Length, g.Elements[1].Length, 1e-12, "y su longitud");
            Pt056(ed4.Elements[1].X, ed4.Elements[1].Y, 420070, 4169000, "la curva se traslada");
            Near056(ed4.Elements[2].Pk, 70 + g.Elements[1].Length, 1e-9, "PK de la recta 2");
            // editar la curva (R 80, misma L): la recta 2 gira con ella
            var ed5 = TraceGroupOps.EditElement(g, 1, TraceElement.NewArc(g.Elements[1].X, g.Elements[1].Y, 100, -80, g.Elements[1].Length));
            Continuous056(ed5.Elements, "editar la curva");
            Near056(ed5.Elements[2].Length, g.Elements[2].Length, 1e-12, "la recta 2 no se deforma");
            // borrar la curva: la recta 2 llega al final de la recta 1
            var ed6 = TraceGroupOps.Remove(g, 1);
            Check(ed6.Elements.Count == 2 && ed6.Source.SequenceEqual(new[] { 0, 2 }), "borrar dentro del grupo");
            Pt056(ed6.Elements[1].X, ed6.Elements[1].Y, 420079.2893, 4169000, "borrar: la recta 2 llega al final de la 1");
            Continuous056(ed6.Elements, "borrar");
            Near056(ed6.Elements[1].Pk, g.Elements[0].Length, 1e-9, "borrar: PK");
            // P.K.: la curva en PK 500
            var gp = g.Clone();
            TraceGroupOps.SetPk(gp, 1, 500);
            Near056(gp.Elements[1].Pk, 500, 1e-9, "PK pedido"); Near056(gp.StartPk, 500 - g.Elements[0].Length, 1e-9, "PK inicial");
            // Invertir
            var inv = g.Reversed();
            Pt056(inv.Elements[0].X, inv.Elements[0].Y, 420170.7107, 4169070.7107, "invertir: origen");
            NearGon056(inv.Elements[0].Azimuth, 250, "invertir: azimut"); Check(inv.Elements[1].Radius > 0, "invertir: radio");
            Near056(inv.StartPk, 0, 1e-12, "invertir: PK inicial"); Continuous056(inv.Elements, "invertir");
            var inv2 = inv.Reversed();
            Pt056(inv2.Elements[2].X, inv2.Elements[2].Y, g.Elements[2].X, g.Elements[2].Y, "invertir dos veces", 1e-9);
        }

        static void TestSubstitute057()
        {
            var g = Vertex057(4169000, 50);
            // tramo: la curva partida en dos y copiada aparte
            TraceElement a, b;
            TraceGroupOps.Split(g.Elements[1], 10, out a, out b);
            var tramo = new List<TraceElement> { a, b };
            TraceGroupOps.Translate(tramo, 1000, 500);
            var ed = TraceGroupOps.Substitute(g, 1, tramo);
            Check(ed.Elements.Count == 4 && ed.Source.SequenceEqual(new[] { 0, 3, 4, 2 }), "sustituir: destino con el tramo (" + string.Join(",", ed.Source) + ")");
            Continuous056(ed.Elements, "sustituir");
            Pt056(ed.Elements[1].X, ed.Elements[1].Y, 420079.2893, 4169000, "el tramo vuelve a su sitio");
            Near056(ed.Elements[3].Pk, g.Elements[2].Pk, 1e-9, "PK de la recta 2");
            Throws056(() => TraceGroupOps.Substitute(g, 2, tramo), "azimut distinto en el nudo", "Los azimuts son distintos");
            var corto = new List<TraceElement> { a.Clone() };
            Throws056(() => TraceGroupOps.Substitute(g, 1, corto), "el final no cae en un nudo");
        }

        static void TestAxis057()
        {
            // O: 170B-170D convertido a eje (Eje1, PK 0): nodos de alineaciones_057.EJE
            var g = Vertex057(4169000, 50);
            List<TraceJoint> joints;
            var axis = TraceAxis.ToAxis(g.Elements, "Eje1", 0, 80, "Carretera general", out joints);
            Check(joints.Count == 0 && axis.Elements.Count == 3, "eje de tres elementos continuos");
            var nodes = axis.ToNodes();
            var exp = new[] {
                new[] { 0.0, 420000.0, 4169000.00000003, 100.00000003, 0.0 },
                new[] { 79.28932188, 420079.28932191, 4169000.0, 99.99999996, -50.0 },
                new[] { 118.55923005, 420114.64466094, 4169014.64466094, 49.99999999, 0.0 },
                new[] { 197.84855176, 420170.710678, 4169070.710678, 49.99999999, 0.0 } };
            Check(nodes.Count == 4, "4 nodos");
            for (int i = 0; i < 4; i++)
            {
                Near056(nodes[i].Pk, exp[i][0], 1e-3, "nodo " + i + ": PK");
                Pt056(nodes[i].X, nodes[i].Y, exp[i][1], exp[i][2], "nodo " + i);
                NearGon056(nodes[i].Azimuth, exp[i][3], "nodo " + i + ": azimut");
                Near056(nodes[i].Radius, exp[i][4], 1e-9, "nodo " + i + ": radio");
            }
            Check(axis.Name == "Eje1" && axis.Speed == 80 && axis.Category == "Carretera general", "datos del eje");
            // P: del eje a elementos (Desagrupar un eje)
            var back = TraceAxis.FromAxis(axis);
            Check(back.Elements.Count == 3 && back.Elements[1].Kind == TraceKind.Arc && Math.Abs(back.Elements[1].Radius + 50) < 1e-9, "eje → elementos");
            Near056(back.Elements[2].Pk, 118.55923005, 1e-3, "eje → elementos: PK");
            // informe de continuidad: un hueco
            var broken = g.Clone(); broken.Elements[2].X += 0.5;
            TraceAxis.ToAxis(broken.Elements, "Eje1", 0, 80, "", out joints);
            Check(joints.Count == 1 && joints[0].Index == 2 && Math.Abs(joints[0].Gap - 0.5) < 1e-6, "informe: un hueco de 0,5 m");
            // clotoide entre dos radios en el eje (P-1)
            foreach (var k in new[] { TraceElement.NewClothoid(1000, 2000, 30, 100, 50, 70), TraceElement.NewClothoid(1000, 2000, 30, -50, -100, 70), TraceElement.NewClothoid(1000, 2000, 30, 0, 60, 40), TraceElement.NewClothoid(1000, 2000, 30, -60, 0, 40) })
            {
                var ae = k.ToAxisElement();
                for (int i = 0; i <= 50; i++)
                {
                    double s = k.Length * i / 50, x1, y1, a1, x2, y2, a2;
                    k.PointAt(s, out x1, out y1, out a1); ae.PointAt(s, out x2, out y2, out a2);
                    Pt056(x2, y2, x1, y1, "eje R1-R2 en s=" + s, 1e-6); NearGon056(a2, a1, "azimut en s=" + s);
                    Near056(ae.RadiusAt(s), k.RadiusAt(s), 1e-6 * Math.Max(1, Math.Abs(k.RadiusAt(s))), "radio en s=" + s);
                }
                NearGon056(ae.EndAzimuth, k.EndAzimuth, "azimut final");
                // datos del eje en el dibujo: R2 se deduce de L, A y R
                Near056(AxisElement.Radius2From(ae.Radius, ae.Length, ae.ClothoidA), ae.Radius2, 1e-6, "R2 deducido");
                var kb = TraceElement.FromAxisElement(ae);
                Near056(kb.Re, k.Re, 1e-6, "vuelta: Re"); Near056(kb.Rs, k.Rs, 1e-6, "vuelta: Rs");
            }
            var ovoid = new TraceGroup();
            var o1 = TraceElement.NewArc(0, 0, 0, 100, 30);
            double ox, oy; o1.EndPoint(out ox, out oy);
            var o2 = TraceElement.NewClothoid(ox, oy, o1.EndAzimuth, 100, 50, 70);
            ovoid.Elements.Add(o1); ovoid.Elements.Add(o2); ovoid.Renumber(0);
            var oax = TraceAxis.ToAxis(ovoid.Elements, "Ovoide", 0, 80, "", out joints);
            Check(oax.Elements[1].Radius2 == 100 && oax.Elements[1].Radius == 50 && oax.Elements[1].Entering, "eje con ovoide");
            Check(AxisEdit.Reverse(oax).Elements[0].Radius2 == -100, "invertir el eje conserva R2");
            // .EJE con clotoide entre dos curvas: oráculo de el programa de referencia (§73, ovoide_ref.EJE del grupo 1D7C-1D7D-1DE5): el nodo lleva A y el radio
            // del final de la clotoide; su radio inicial es el de la curva anterior
            var c1 = TraceElement.NewArc(420100, 4172800, 100, 100, 132.58335069);
            double ox1, oy1; c1.EndPoint(out ox1, out oy1);
            var k12 = TraceElement.NewClothoid(ox1, oy1, c1.EndAzimuth, 100, 50, 70.13747897);
            double ox2, oy2; k12.EndPoint(out ox2, out oy2);
            var c2 = TraceElement.NewArc(ox2, oy2, k12.EndAzimuth, 50, 235.66954408 - 132.58335069 - k12.Length);
            var tax = TraceAxis.ToAxis(new[] { c1, k12, c2 }, "Eje1", 0, 80, "Carretera general", out joints);
            var tn = tax.ToNodes();
            var texp = new[] {
                new[] { 0.0, 420099.99999998, 4172800.0, 100.0, 0.0, 100.0 },
                new[] { 132.58335069, 420197.01463637, 4172724.25202601, 184.40509190, 70.13747897, 50.0 },
                new[] { 181.77601026, 420193.04760989, 4172676.33973663, 231.38062151, 0.0, 50.0 },
                new[] { 235.66954408, 420149.00000003, 4172650.0, 299.99999996, 0.0, 0.0 } };
            Check(tn.Count == 4, "ovoide: 4 nodos");
            for (int i = 0; i < 4; i++)
            {
                Near056(tn[i].Pk, texp[i][0], 1e-3, "ovoide, nodo " + i + ": PK");
                Pt056(tn[i].X, tn[i].Y, texp[i][1], texp[i][2], "ovoide, nodo " + i);
                // a la tolerancia de el programa de referencia (0,0001 gon): su .EJE no es coherente a más precisión (la longitud redondeada de la curva da 184,40518 y escribe 184,40509)
                Check(Math.Abs(AxisMath.DiffGon(tn[i].Azimuth, texp[i][3])) <= TraceFit.AngTol, "ovoide, nodo " + i + ": azimut " + tn[i].Azimuth + " y se esperaba " + texp[i][3]);
                Near056(tn[i].ClothoidParameter, texp[i][4], 1e-6, "ovoide, nodo " + i + ": A");
                Near056(tn[i].Radius, texp[i][5], 1e-6, "ovoide, nodo " + i + ": radio");
            }
            // y se lee: curva, clotoide de R 100 a R 50 y curva, sin avisos
            var eread = AxisEje.FromDocument(EjeFile.Parse(EjeFile.ToText(AxisEje.ToDocument(tax)), null));
            Check(eread.Elements.Count == 3 && eread.Elements[1].IsBetweenRadii && Math.Abs(eread.Elements[1].Radius - 50) < 1e-9 && Math.Abs(eread.Elements[1].Radius2 - 100) < 1e-9 && eread.Issues.Count == 0,
                "ovoide leído del .EJE: " + string.Join(" | ", eread.Issues.Select(x => x.Message)));
            double bx, by; eread.Elements[2].EndPoint(out bx, out by);
            Pt056(bx, by, 420149.00000003, 4172650.0, "ovoide leído: final");
        }

        static void TestSpeed057()
        {
            // 100 elementos: recta y curva alternas, desordenados; agrupar y editar ≤ 200 ms (RNF-2)
            var els = new List<TraceElement>();
            double x = 0, y = 0, az = 100;
            for (int i = 0; i < 100; i++)
            {
                var e = i % 2 == 0 ? TraceElement.NewLine(x, y, az, 20) : TraceElement.NewArc(x, y, az, (i % 4 == 1 ? 1 : -1) * 200, 30);
                els.Add(e); e.EndPoint(out x, out y); az = e.EndAzimuth;
            }
            var rnd = new Random(57);
            var shuffled = els.OrderBy(e => rnd.Next()).Select(e => e.Clone()).ToList();
            var sw = Stopwatch.StartNew();
            var c = TraceGroupOps.Chain(shuffled, 0, 0, 0);
            var ed = TraceGroupOps.EditElement(c.Group, 3, TraceElement.NewArc(c.Group.Elements[3].X, c.Group.Elements[3].Y, c.Group.Elements[3].Azimuth, c.Group.Elements[3].Radius * 1.1, 30));
            var cont = TraceGroup.Continuity(ed.Elements);
            sw.Stop();
            Check(c.Group.Elements.Count == 100 && cont.Count == 0, "100 elementos agrupados y continuos");
            Check(sw.ElapsedMilliseconds <= 200, "rendimiento: " + sw.ElapsedMilliseconds + " ms");
        }
    }
}
