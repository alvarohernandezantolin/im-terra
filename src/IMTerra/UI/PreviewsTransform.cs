using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using IMTerra.Commands;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        // Vistas previas de las transformaciones de coordenadas (spec 024): una figura de muestra «antes» y «después», sin la traslación (que la sacaría del cuadro).

        static CurveLine TrShape()
        {
            // una «casa» con una diagonal: se ve el giro, la escala, la no ortogonalidad y la perspectiva
            var l = new CurveLine(); l.Closed = true;
            foreach (var p in new[] { new[] { 0.0, 0 }, new[] { 100.0, 0 }, new[] { 100.0, 60 }, new[] { 50.0, 95 }, new[] { 0.0, 60 } }) l.Pts.Add(new XYZ(p[0], p[1], 0));
            return l;
        }

        static LocalTransform TrWithoutShift(LocalTransform t)
        {
            var c = t.Clone();
            switch (c.Method)
            {
                case TransformMethod.Affine2D: case TransformMethod.Projective2D: c.P[2] = 0; c.P[5] = 0; break;
                case TransformMethod.Helmert3D: c.P[0] = c.P[1] = c.P[2] = 0; break;
                case TransformMethod.Translation3D: c.P[0] = c.P[1] = c.P[2] = 0; break;
                default: c.P[0] = 0; c.P[1] = 0; break;
            }
            return c;
        }

        /// <summary>Transformación de muestra de cada método (los valores se ven exagerados para que se aprecie).</summary>
        static LocalTransform TrSample(TransformMethod m)
        {
            var t = new LocalTransform(m);
            switch (m)
            {
                case TransformMethod.Helmert2D: case TransformMethod.Helmert2DVertical: case TransformMethod.Helmert2DVerticalSlopes: t.P[2] = 1.25; t.P[3] = 0.35; break;
                case TransformMethod.Affine2D: t.P[0] = 1.3; t.P[1] = 0.35; t.P[3] = -0.1; t.P[4] = 0.8; break;
                case TransformMethod.Projective2D: t.P[0] = 1.1; t.P[1] = 0.15; t.P[3] = 0.05; t.P[4] = 0.95; t.P[6] = 0.004; t.P[7] = -0.002; break;
                case TransformMethod.Helmert3D: t.P[6] = 1.2; t.P[5] = 0.4; t.P[3] = 0.15; break;
            }
            return t;
        }

        static CurveLine TrApply(CurveLine l, LocalTransform t)
        {
            var r = new CurveLine(); r.Closed = l.Closed;
            foreach (var p in l.Pts) { var q = t.Apply(p); r.Pts.Add(new XYZ(q.X, q.Y, 0)); }
            return r;
        }

        static void TransformPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var shape = TrShape();
            string[] info; string note;
            if (opt is TransformDefineOptions d)
            {
                LocalTransform t = null; string err = null;
                bool byParams = d.Source == OrigenTransformacion.Parametros;
                var m = (TransformMethod)(int)d.Method;
                if (byParams) { try { t = TransformCommands.FromParameters(d); } catch (Exception ex) { err = ex.Message; } }
                if (t == null) t = TrSample(m);
                var view = TrWithoutShift(t);
                CvPair(g, r, new[] { shape }, new[] { TrApply(shape, view) }, new[] { CvBefore }, new[] { CvAfter }, true);
                info = new[] { LocalTransform.DisplayName(m) + (byParams ? " con los parámetros escritos" : " (efecto de muestra, exagerado)"),
                    err ?? ("Escala " + N(view.ScaleX) + (view.Method == TransformMethod.Affine2D ? " / " + N(view.ScaleY) : "") + ", giro " + AngleFormat.ToDms(view.RotationRad, 0)) };
                note = "Sin la traslación para que se vea la deformación. Con pares de puntos se calcula el ajuste y se muestran los residuos.";
            }
            else if (opt is ScaleConvertOptions s)
            {
                double k = s.Factor;
                var big = TrWithoutShift(ScaleHomothety.AsTransform(0, 0, 1 + (k - 1) * 100));
                var cen = new CurveLine(); cen.Closed = true;
                foreach (var p in shape.Pts) cen.Pts.Add(new XYZ(p.X - 50, p.Y - 47, 0));
                var after = new CurveLine(); after.Closed = true;
                foreach (var p in cen.Pts) after.Pts.Add(new XYZ(p.X * (1 + (k - 1) * 100), p.Y * (1 + (k - 1) * 100), 0));
                CvPair(g, r, new[] { cen }, new[] { after }, new[] { CvBefore }, new[] { CvAfter }, true);
                info = new[] { "Factor " + k.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture) + (s.FactorSource == OrigenFactorEscala.UTM ? " (se recalcula con la X del origen)" : "") + ", origen: " + s.Origin,
                    "Efecto exagerado ×100 en la muestra" };
                note = "Homotecia desde el origen: la distancia al origen se multiplica por el factor; la cota no cambia.";
            }
            else return;
            Info(g, r, false, info);
            Note(g, r, note);
        }
    }
}
