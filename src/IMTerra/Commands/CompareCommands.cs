using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.CompareCommands))]

namespace IMTerra.Commands
{
    /// <summary>Superficies del trabajo y comparación de superficies en perfiles (spec 042).</summary>
    public class CompareCommands
    {
        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is System.IO.IOException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        /// <summary>Conjunto del dibujo activo, con los avisos de lectura en la línea de comandos.</summary>
        internal static SurfaceSet LoadSet()
        {
            var w = new List<string>();
            var set = SurfaceSetService.Load(CadUtil.Doc.Database, w);
            foreach (string m in w.Take(5)) CadUtil.Msg("  " + m);
            return set;
        }

        internal static void SaveSet(SurfaceSet set)
        {
            using (CadUtil.Doc.LockDocument()) SurfaceSetService.Save(CadUtil.Doc.Database, set);
        }

        [CommandMethod("ITCP", "ITSUPCONJUNTO", CommandFlags.Modal)]
        public void SetCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var set = LoadSet();
                using (var f = new SurfaceSetForm(set, () => { var s = SurfaceManager.Get(db); return s == null ? null : (string.IsNullOrWhiteSpace(s.Name) ? System.IO.Path.GetFileNameWithoutExtension(s.SourcePath ?? "") : s.Name); }))
                {
                    if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) return;
                    var res = f.Result;
                    SaveSet(res);
                    var r = res.Reference();
                    CadUtil.Msg("Superficies del trabajo: " + res.Items.Count + (r != null ? "; referencia «" + r.Name + "»" : "") + ".");
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
