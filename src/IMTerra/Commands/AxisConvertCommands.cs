using System;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.AxisConvertCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Ejes ▸ Utilidades ▸ <i>Convertir Ejes…</i> (spec 062c, RF-5): el cuadro «Conversión de Ficheros de Ejes» con los seis formatos de
    /// <see cref="AxisFormat"/>. <i>Desde REF</i> escribe un eje del dibujo o un .EJE en el formato; <i>A REF</i> lee el fichero, pide velocidad y
    /// categoría (D-6), escribe el .EJE y lo dibuja como <c>ITEJEIMPORTAR</c> (D-7). Cada salida tiene su <c>Run…</c> para la sonda.
    /// </summary>
    public class AxisConvertCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static AxisUtilSettings Cfg { get { return AppSettings.Current.Axis.Util; } }
        static AxisConvertOptions Entry { get { return AppSettings.Current.Axis.Convert; } }
        static string F4(double v) { return v.ToString("0.0000", Inv); }

        static void Fail(System.Exception ex)
        {
            if (ex is ArgumentException || ex is InvalidOperationException || ex is FormatException || ex is IOException) CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        /// <summary>Categoría como un solo campo de la cabecera del .EJE (como <see cref="AxisEje.ToDocument"/>).</summary>
        internal static string HeaderCategory(string category)
        {
            string c = string.Join("_", (category ?? "").Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));
            return c.Length == 0 ? AxisEje.DefaultCategory : c;
        }

        /// <summary>Desde REF: escribe los nodos en el formato y devuelve el mensaje.</summary>
        internal static string RunFromRefFormat(EjeDocument doc, AxisFormat f, string path)
        {
            AxisConverter.Write(doc, f, path, true);
            return "Eje escrito en " + path + " (" + AxisFormats.Name(f) + "): " + (doc.Elements.Count - 1) + " tramos, PK " + F4(doc.Elements[0].Pk) + " a "
                + F4(doc.Elements[doc.Elements.Count - 1].Pk) + ".";
        }

        /// <summary>
        /// A REF: lee la alineación <paramref name="alignment"/> del fichero, escribe el .EJE con la cabecera de velocidad y categoría y, si se pide, lo
        /// dibuja con las opciones de <c>ITEJEIMPORTAR</c>. Devuelve el mensaje.
        /// </summary>
        internal static string RunToRefFormat(Database db, string source, AxisFormat f, int alignment, string ejePath, double speed, string category, bool draw, out ObjectId created)
        {
            created = ObjectId.Null;
            var doc = AxisConverter.Read(source, f, alignment);
            doc.HasHeader = true; doc.Norm = HeaderCategory(category); doc.Speed = speed; doc.Extra = "0";
            var axis = AxisEje.FromDocument(doc); // comprueba que es un eje antes de escribir nada
            EjeFile.Write(doc, ejePath, true);
            string msg = "Convertido " + Path.GetFileName(source) + " (" + AxisFormats.Name(f) + ") a " + ejePath + ": " + (doc.Elements.Count - 1) + " tramos.";
            foreach (var i in axis.Issues) msg += "\n  · " + i.Message;
            if (!draw) return msg;
            var o = AppSettings.Current.Axis.Import;
            var io = new AxisImportOptions { File = ejePath, Layer = o.Layer, ClothoidInterval = o.ClothoidInterval };
            return msg + "\n" + AxisCommands.RunImport(db, io, out created);
        }

        /// <summary>«Seleccione eje/Fichero:» como nodos de .EJE: el .EJE tal cual o el eje del dibujo; null si se anula.</summary>
        static EjeDocument PickSource(Database db, out string name)
        {
            name = "Eje1";
            var po = new PromptEntityOptions("\nSeleccione eje/Fichero: ") { AllowNone = false };
            po.SetRejectMessage("\nLa entidad no es un eje");
            po.AddAllowedClass(typeof(Polyline), false); po.AddAllowedClass(typeof(Polyline2d), false);
            po.Keywords.Add("Fichero");
            var pr = CadUtil.Ed.GetEntity(po);
            if (pr.Status == PromptStatus.Keyword)
            {
                using (var dlg = new OpenFileDialog { Title = "Fichero de Eje", Filter = "Eje de REF (*.EJE)|*.EJE|Todos (*.*)|*.*" })
                {
                    if (dlg.ShowDialog() != DialogResult.OK) return null;
                    name = Path.GetFileNameWithoutExtension(dlg.FileName);
                    return EjeFile.Read(dlg.FileName);
                }
            }
            if (pr.Status != PromptStatus.OK) return null;
            var axis = AxisCreateCommands.LoadAxis(db, pr.ObjectId, null);
            if (!string.IsNullOrWhiteSpace(axis.Name)) name = axis.Name;
            return AxisEje.ToDocument(axis);
        }

        [CommandMethod("ITCP", "ITEJECONVERTIR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ConvertCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                AxisFormat f; bool toRefFormat;
                using (var form = new AxisConvertForm(Cfg.ConvertInput, Cfg.ConvertOutput))
                {
                    if (AcApp.ShowModalDialog(null, form, false) != DialogResult.OK) return;
                    if (form.InputIndex >= 0) Cfg.ConvertInput = form.InputIndex;
                    if (form.OutputIndex >= 0) Cfg.ConvertOutput = form.OutputIndex;
                    AppSettings.Save();
                    f = form.Format; toRefFormat = form.ToRefFormat;
                }
                if (toRefFormat) ToRefFormat(db, f); else FromRefFormat(db, f);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        static void FromRefFormat(Database db, AxisFormat f)
        {
            string name;
            var doc = PickSource(db, out name);
            if (doc == null) return;
            string ext = AxisFormats.Extension(f);
            using (var dlg = new SaveFileDialog { Title = "Fichero de salida (" + AxisFormats.Name(f) + ")", Filter = AxisFormats.Filter(f), FileName = name + ext, DefaultExt = ext.TrimStart('.'), OverwritePrompt = true })
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;
                CadUtil.Msg(RunFromRefFormat(doc, f, dlg.FileName));
            }
        }

        static void ToRefFormat(Database db, AxisFormat f)
        {
            string source; int alignment = 0;
            using (var dlg = new OpenFileDialog { Title = "Fichero de origen (" + AxisFormats.Name(f) + ")", Filter = AxisFormats.Filter(f) })
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;
                source = dlg.FileName;
            }
            string name = Path.GetFileNameWithoutExtension(source);
            if (f == AxisFormat.LandXml)
            {
                var names = AxisConverter.AlignmentNames(source);
                alignment = AxisConvertForm.ChooseAlignment(null, names);
                if (alignment < 0) return;
                if (!string.IsNullOrWhiteSpace(names[alignment])) name = names[alignment];
            }
            string ejePath;
            using (var dlg = new SaveFileDialog { Title = "Fichero de Eje", Filter = "Eje de REF (*.EJE)|*.EJE", FileName = name + ".EJE", DefaultExt = "EJE", OverwritePrompt = true, InitialDirectory = Path.GetDirectoryName(source) })
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;
                ejePath = dlg.FileName;
            }
            double speed;
            while (true)
            {
                if (!Prompts.Double("Velocidad <" + F4(Entry.Speed) + ">: ", Entry.Speed, out speed)) return;
                if (speed > 0) break;
                CadUtil.Msg("** La velocidad debe ser positiva.");
            }
            string cat = Prompts.String("Categoría", Entry.Category);
            if (cat == null) return;
            Entry.Speed = speed; Entry.Category = HeaderCategory(cat);
            AppSettings.Save();
            ObjectId created;
            CadUtil.Msg(RunToRefFormat(db, source, f, alignment, ejePath, speed, cat, true, out created));
        }
    }
}
