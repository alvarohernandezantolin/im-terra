using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Cubicación: informe de texto y CSV (RF-15, RF-16; plan D-14).</summary>
    static partial class Program
    {
        static string VolWithCulture(string culture, Func<string> f)
        {
            var old = Thread.CurrentThread.CurrentCulture;
            try { Thread.CurrentThread.CurrentCulture = new CultureInfo(culture); return f(); }
            finally { Thread.CurrentThread.CurrentCulture = old; }
        }

        static void VolHas(string text, string part)
            => Check(text.Contains(part), "el informe debe contener «" + part + "»:\n" + text);

        static void TestVolumeReportText()
        {
            var a = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 10); a.Name = "terreno";
            var b = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 9); b.Name = "proyecto";
            var o = new VolumeOptions();
            var r = VolumeEngine.Compute(a, b, o);
            var when = new DateTime(2026, 11, 20, 15, 30, 5);
            string text = VolumeReport.ToText(r, o, "terreno.mde", "proyecto.mde", when);

            // Los siete valores con tres decimales, el método y la celda, las superficies y la fecha
            VolHas(text, "Volumen en desmonte"); VolHas(text, "100.000"); VolHas(text, "Volumen en terraplén"); VolHas(text, "0.000");
            VolHas(text, "Diferencia"); VolHas(text, "Volumen de tierra vegetal");
            VolHas(text, "Área en desmonte"); VolHas(text, "Área en terraplén"); VolHas(text, "Área sin volumen");
            VolHas(text, "Mallas"); VolHas(text, "1.000 m");
            VolHas(text, "terreno.mde"); VolHas(text, "proyecto.mde"); VolHas(text, "2026-11-20 15:30:05");
            // Parámetros por defecto
            VolHas(text, "Diferencia mínima de cotas: 0.010"); VolHas(text, "Contorno: no"); VolHas(text, "Filtro de cotas: no"); VolHas(text, "Tierra vegetal: no");
            Check(!text.Contains("Volumen calculado"), "sin factores ni iniciales no se repite el volumen calculado");

            // Misma salida con cualquier cultura
            string es = VolWithCulture("es-ES", () => VolumeReport.ToText(r, o, "terreno.mde", "proyecto.mde", when));
            string en = VolWithCulture("en-US", () => VolumeReport.ToText(r, o, "terreno.mde", "proyecto.mde", when));
            Check(es == en && es == text, "el informe no depende de la cultura");

            // Con todas las opciones: parámetros y volumen calculado
            var o2 = new VolumeOptions
            {
                CutFactor = 2, FillFactor = 0.5, InitialCut = 100, InitialFill = 50, MinDifference = 0.02, UseZFilter = true, ZMin = 5, ZMax = 12, TopsoilThickness = 0.3,
                Contour = new List<List<XYZ>> { VolRect(1.2, 1.2, 5.8, 5.8), VolRect(2.2, 2.2, 3.8, 3.8) }
            };
            var r2 = VolumeEngine.Compute(a, VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 9), o2);
            string t2 = VolumeReport.ToText(r2, o2, "terreno.mde", "proyecto.mde", when);
            VolHas(t2, "Diferencia mínima de cotas: 0.020"); VolHas(t2, "Factor de desmonte: 2.000"); VolHas(t2, "Factor de terraplén: 0.500");
            VolHas(t2, "Volumen inicial de desmonte: 100.000"); VolHas(t2, "Volumen inicial de terraplén: 50.000");
            VolHas(t2, "Contorno: sí (2 anillos)"); VolHas(t2, "Filtro de cotas: 5.000 a 12.000"); VolHas(t2, "Tierra vegetal: 0.300 m");
            VolHas(t2, "Volumen calculado");

            // Método exacto
            var ta = VolSquareTin(0, 0, 10, 10, 10); var tb = VolSquareTin(0, 0, 10, 10, 9);
            var ex = VolumeEngine.Compute(ta, tb, VolExact());
            string t3 = VolumeReport.ToText(ex, VolExact(), "a.SUP", "b.SUP", when);
            VolHas(t3, "Triangulación exacta"); Check(!t3.Contains("Dimensión de celda"), "el método exacto no tiene celda");
            VolHas(t3, "100.000");

            // Entradas nulas: error claro
            try { VolumeReport.ToText(null, o, "a", "b", when); throw new Exception("debía fallar"); }
            catch (ArgumentNullException) { }
        }
    }
}
