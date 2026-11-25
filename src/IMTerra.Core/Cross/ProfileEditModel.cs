using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Resultado de una operación del editor de perfiles: si se hizo, el motivo si no y cuántos vértices afectó (spec 037b, RF-12). Esqueleto de T9.1.</summary>
    public sealed class ProfileEditResult
    {
        public bool Ok;
        public string Message = "";
        /// <summary>Índice del vértice afectado (o -1) y número de vértices cambiados.</summary>
        public int Index = -1, Count;
    }

    /// <summary>Modelo de edición del «Editor de transversales» (spec 037b, RF-12). Esqueleto de T9.1: todo lanza <see cref="NotImplementedException"/>.</summary>
    public sealed class ProfileEditModel
    {
        /// <summary>Distancia mínima entre dos vértices de un corte (m): no se admiten dos cotas a la misma distancia (§3.33; el programa de referencia funde a menos de 1 mm).</summary>
        public const double MinGap = 0.001;

        public ProfileEditModel(TraDocument doc) { throw new NotImplementedException(); }
        public TraDocument Document { get { throw new NotImplementedException(); } }
        public bool Modified { get { throw new NotImplementedException(); } }
        public int ProfileCount { get { throw new NotImplementedException(); } }
        public int ProfileIndex { get { throw new NotImplementedException(); } }
        public TraProfile Current { get { throw new NotImplementedException(); } }
        public double Pk { get { throw new NotImplementedException(); } }
        public List<double> Pks { get { throw new NotImplementedException(); } }
        public bool GoToIndex(int index) { throw new NotImplementedException(); }
        public bool GoToPk(double pk) { throw new NotImplementedException(); }
        public bool First() { throw new NotImplementedException(); }
        public bool Last() { throw new NotImplementedException(); }
        public bool Next() { throw new NotImplementedException(); }
        public bool Previous() { throw new NotImplementedException(); }
        public bool IsAxisVertex(int index) { throw new NotImplementedException(); }
        public IList<int> Selection { get { throw new NotImplementedException(); } }
        public void Select(IEnumerable<int> indices) { throw new NotImplementedException(); }
        public ProfileEditResult MoveVertex(int index, double offset, double elevation) { throw new NotImplementedException(); }
        public ProfileEditResult SetCode(int index, string code) { throw new NotImplementedException(); }
        public ProfileEditResult InsertVertex(double offset, double elevation, string code = null) { throw new NotImplementedException(); }
        public ProfileEditResult DeleteVertex(int index) { throw new NotImplementedException(); }
        public ProfileEditResult DeleteRange(int from, int to) { throw new NotImplementedException(); }
        public ProfileEditResult DeleteInWindow(double offsetMin, double offsetMax, double elevationMin, double elevationMax) { throw new NotImplementedException(); }
        public ProfileEditResult DeleteSelected() { throw new NotImplementedException(); }
        public ProfileEditResult ReplaceProfile(double pk, IList<TraPoint> points) { throw new NotImplementedException(); }
        public ProfileEditResult MergePoints(IList<TraPoint> points, bool replaceRange) { throw new NotImplementedException(); }
        public ProfileEditResult DeleteProfile() { throw new NotImplementedException(); }
        public bool CanUndo { get { throw new NotImplementedException(); } }
        public bool CanRedo { get { throw new NotImplementedException(); } }
        public ProfileEditResult Undo() { throw new NotImplementedException(); }
        public ProfileEditResult Redo() { throw new NotImplementedException(); }
        public string Save(string path, bool backup) { throw new NotImplementedException(); }
    }
}
