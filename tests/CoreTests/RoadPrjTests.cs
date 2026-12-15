using System;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de lectura del proyecto .PRJ de referencia (spec 020: RF-7, RF-12, RF-13).</summary>
    static partial class Program
    {
        const string PrjText =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" +
            ("<" + RefProgram.ProjectRoot + " xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\">\r\n") +
            "  <Elemento Fichero=\"Solera.dwg\" Descripcion=\"\" Obsoleto=\"false\" Expandido=\"false\" />\r\n" +
            "  <Elemento Fichero=\"Ptec\\Surfaces\\Superficie_1.sup\" Descripcion=\"surface\" Obsoleto=\"true\" Expandido=\"true\">\r\n" +
            "    <Influencias>Solera.LON</Influencias>\r\n" +
            "    <Influencias>Solera.SOB</Influencias>\r\n" +
            "    <Dependencias>Solera.EJE</Dependencias>\r\n" +
            "  </Elemento>\r\n" +
            "  <Parametro Nombre=\"Fecha\" Valor=\"01/01/2025\" />\r\n" +
            "  <Parametro Nombre=\"Autor\" Valor=\"Mu\u00f1oz\" />\r\n" +
            "  <TabIndex>2</TabIndex>\r\n" +
            ("</" + RefProgram.ProjectRoot + ">\r\n");

        static void AssertPrjRejected(Action a, string contains)
        {
            try { a(); }
            catch (RoadFormatException e)
            {
                Check(e.Message.IndexOf(contains, StringComparison.OrdinalIgnoreCase) >= 0, "mensaje esperado con '" + contains + "': " + e.Message);
                return;
            }
            throw new Exception("Comprobación fallida: debería rechazarse (" + contains + ")");
        }

        /// <summary>T6.2 (RF-7): lectura del proyecto .PRJ con XML seguro; los .PRJ de ESRI se rechazan con un error claro.</summary>
        static void TestRoadPrjRead()
        {
            var d = PrjFile.Parse(PrjText, @"C:\proy\Solera.PRJ");
            Check(d.Elements.Count == 2 && d.Parameters.Count == 2 && d.TabIndex == 2 && d.Issues.Count == 0, "estructura");
            var e0 = d.Elements[0];
            Check(e0.File == "Solera.dwg" && e0.Description == "" && !e0.Obsolete && !e0.Expanded && e0.Influences.Count == 0 && e0.Dependencies.Count == 0, "primer elemento");
            var e1 = d.Elements[1];
            Check(e1.File == @"Ptec\Surfaces\Superficie_1.sup" && e1.Description == "surface" && e1.Obsolete && e1.Expanded, "segundo elemento");
            Check(string.Join(",", e1.Influences) == "Solera.LON,Solera.SOB" && string.Join(",", e1.Dependencies) == "Solera.EJE", "influencias y dependencias");
            Check(d.Parameters[0].Name == "Fecha" && d.Parameters[0].Value == "01/01/2025" && d.Parameters[1].Value == "Mu\u00f1oz", "parámetros (UTF-8)");
            Check(d.FullPath(e1) == @"C:\proy\Ptec\Surfaces\Superficie_1.sup" && d.FullPath(e0) == @"C:\proy\Solera.dwg", "rutas relativas a la carpeta del .PRJ");
            Check(PrjFile.Parse(PrjText, "Solera.PRJ").FullPath(e0) == "Solera.dwg", "sin carpeta");

            // Elementos desconocidos: aviso; atributos de tipo raro: aviso
            var odd = PrjFile.Parse(PrjText.Replace("<TabIndex>2</TabIndex>", "<Otro>x</Otro>").Replace("Obsoleto=\"true\"", "Obsoleto=\"quizas\""), "odd.PRJ");
            Check(odd.Issues.Count == 2 && !odd.Elements[1].Obsolete, "avisos: " + string.Join("; ", odd.Issues));

            // No es un proyecto de referencia
            AssertPrjRejected(() => PrjFile.Parse("PROJCS[\"ETRS_1989_UTM_Zone_30N\",GEOGCS[\"GCS_ETRS_1989\"]]", "13_01_Provincia.prj"), "no es un fichero de proyecto");
            AssertPrjRejected(() => PrjFile.Parse("<?xml version=\"1.0\"?><Otro/>", "otro.PRJ"), "no es un fichero de proyecto");
            AssertPrjRejected(() => PrjFile.Parse(("<?xml version=\"1.0\"?><" + RefProgram.ProjectRoot + "><Elemento Fichero=\"a\""), "roto.PRJ"), "XML");
            AssertPrjRejected(() => PrjFile.Parse("", "vacio.PRJ"), "vacío");
            AssertPrjRejected(() => PrjFile.Parse(("<?xml version=\"1.0\"?><" + RefProgram.ProjectRoot + "><Elemento Descripcion=\"x\" /></" + RefProgram.ProjectRoot + ">"), "sinfichero.PRJ"), "Fichero");
            var roto = Assert1(() => PrjFile.Parse(("<?xml version=\"1.0\"?>\r\n<" + RefProgram.ProjectRoot + ">\r\n<Elemento Fichero=\"a\"\r\n</" + RefProgram.ProjectRoot + ">"), "roto.PRJ"));
            Check(roto.Line >= 3, "el error XML indica la línea: " + roto.Message);

            // XML hostil: el DTD (y por tanto las entidades externas) está prohibido y nunca se resuelve
            string xxe = ("<?xml version=\"1.0\"?>\r\n<!DOCTYPE " + RefProgram.ProjectRoot + " [<!ENTITY x SYSTEM \"file:///C:/Windows/win.ini\">]>\r\n<" + RefProgram.ProjectRoot + "><Parametro Nombre=\"a\" Valor=\"&x;\"/></" + RefProgram.ProjectRoot + ">");
            AssertPrjRejected(() => PrjFile.Parse(xxe, "xxe.PRJ"), "DTD");

            RunRoadData(() =>
            {
                string[] files = FilesWithExt(Examples25Dir, ".PRJ", true);
                Check(files.Length == 10, "se esperaban 10 .PRJ y hay " + files.Length);
                int projects = 0, esri = 0;
                foreach (string f in files)
                {
                    try
                    {
                        var p = PrjFile.Read(f);
                        projects++;
                        Check(p.Elements.Count > 0 && p.Elements.All(x => x.File.Length > 0), "elementos vacíos en " + f);
                        Check(p.Issues.Count == 0, "avisos inesperados en " + f + ": " + string.Join("; ", p.Issues));
                    }
                    catch (RoadFormatException e)
                    {
                        esri++;
                        Check(e.Message.Contains("no es un fichero de proyecto") && f.IndexOf("Ejemplo06", StringComparison.OrdinalIgnoreCase) >= 0, "rechazo inesperado: " + e.Message);
                    }
                }
                Check(projects == 8 && esri == 2, projects + " proyectos y " + esri + " de ESRI (se esperaban 8 y 2)");
                var s = PrjFile.Read(Ex25(@"Ejemplo08\Resultados\Solera.PRJ"));
                Check(s.Elements.Count == 10 && s.Parameters.Count == 1 && s.Parameters[0].Name == "Fecha" && s.Elements[1].File == "Solera.EJE"
                      && string.Join(",", s.Elements[1].Influences) == "Solera.LON,Solera.SOB" && string.Join(",", s.Elements[3].Dependencies.Count == 0 ? new[] { "" } : s.Elements[3].Dependencies.ToArray()) == "", "Solera.PRJ");
                var p7 = PrjFile.Read(Ex25(@"Ejemplo07\Resultados\Ejemplo07.PRJ"));
                Check(p7.Elements.Count == 6 && p7.Elements[0].File == @"Ptec\Surfaces\Superficie_1.sup" && p7.Elements[0].Description == "surface", "Ejemplo07.PRJ");
                Check(p7.FullPath(p7.Elements[1]).EndsWith(@"Ejemplo07\Resultados\Ptec\Alignments\Eje1.eje", StringComparison.OrdinalIgnoreCase), "ruta completa en subcarpeta");
                var ex = PrjFile.Read(Ex25(@"Ejemplo19\Excavacion.PRJ"));   // contiene caracteres no ASCII (UTF-8)
                Check(ex.Elements.Count >= 1, "Excavacion.PRJ");
            });
        }

        static RoadFormatException Assert1(Action a)
        {
            try { a(); }
            catch (RoadFormatException e) { return e; }
            throw new Exception("Comprobación fallida: debería lanzar RoadFormatException");
        }
    }
}
