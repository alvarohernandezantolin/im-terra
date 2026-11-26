using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Modelo de edición de las capas de firme de una sección tipo (spec 032b1, RF-9): lo que hace el cuadro de <c>ITFIRMECAPAS</c> sin ventana, para poder probarlo.
    /// Trabaja sobre una copia de la sección; <see cref="Save"/> comprueba (RF-2) y escribe el <c>.ITSEC</c> con copia <c>.BAK</c>.
    /// </summary>
    public sealed class PavementLayersModel
    {
        public TypicalSection Section { get; private set; }
        public string Path { get; private set; }

        public PavementLayersModel(TypicalSection section)
        {
            if (section == null) throw new ArgumentException("falta la sección");
            Section = SectionFile.Parse(SectionFile.ToText(section)); // copia profunda; el original no cambia si se anula
        }

        public static PavementLayersModel Open(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new FormatException("Indique el fichero .ITSEC.");
            string full = System.IO.Path.GetFullPath(path.Trim());
            if (!File.Exists(full)) throw new FileNotFoundException("No existe la sección tipo: " + full, full);
            return new PavementLayersModel(SectionFile.Read(full)) { Path = full };
        }

        IList<PlatformVector> Side(int side) { return side < 0 ? Section.Left : Section.Right; }

        public int VectorCount(int side) { return Side(side).Count; }

        PlatformVector Vec(int side, int vector)
        {
            var v = Side(side);
            if (vector < 0 || vector >= v.Count) throw new ArgumentException("El vector " + (vector + 1) + " no existe.");
            return v[vector];
        }

        static string KindName(PlatformKind k) { return k == PlatformKind.Lane ? "Carril" : k == PlatformKind.Shoulder ? "Arcén" : "Berma"; }

        /// <summary>Texto de un vector para la lista: «Izquierda 1 · Carril 3,5 m».</summary>
        public string Label(int side, int vector)
        {
            var v = Vec(side, vector);
            return (side < 0 ? "Izquierda " : "Derecha ") + (vector + 1) + " · " + KindName(v.Kind) + " " + v.Dx.ToString("0.###", CultureInfo.CurrentCulture) + " m";
        }

        public IList<PavementLayer> Layers(int side, int vector) { return Vec(side, vector).Layers; }

        public double Sum(int side, int vector) { return Vec(side, vector).Layers.Sum(l => l.Thickness); }

        public void Add(int side, int vector, PavementLayer layer) { Vec(side, vector).Layers.Add(layer); }

        public void Replace(int side, int vector, int index, PavementLayer layer)
        {
            var l = Vec(side, vector).Layers;
            if (index < 0 || index >= l.Count) throw new ArgumentException("La capa " + (index + 1) + " no existe.");
            if (layer.Assignment == null) layer.Assignment = l[index].Assignment; // editar el nombre, el material o el espesor no quita las unidades de obra
            l[index] = layer;
        }

        /// <summary>Unidades de obra de una capa (spec 032c, RF-11); null si no tiene.</summary>
        public WorkUnitAssignment GetAssignment(int side, int vector, int index)
        {
            var l = Vec(side, vector).Layers;
            if (index < 0 || index >= l.Count) throw new ArgumentException("La capa " + (index + 1) + " no existe.");
            return l[index].Assignment;
        }

        /// <summary>Asigna (o quita, con null) las unidades de obra de una capa; las valida.</summary>
        public void SetAssignment(int side, int vector, int index, WorkUnitAssignment a)
        {
            var l = Vec(side, vector).Layers;
            if (index < 0 || index >= l.Count) throw new ArgumentException("La capa " + (index + 1) + " no existe.");
            if (a != null) a.Validate();
            l[index].Assignment = a == null || a.IsEmpty ? null : a;
        }

        public void Remove(int side, int vector, int index)
        {
            var l = Vec(side, vector).Layers;
            if (index < 0 || index >= l.Count) throw new ArgumentException("La capa " + (index + 1) + " no existe.");
            l.RemoveAt(index);
        }

        /// <summary>Mueve una capa una posición hacia arriba (−1) o hacia abajo (+1); devuelve su nueva posición.</summary>
        public int Move(int side, int vector, int index, int direction)
        {
            var l = Vec(side, vector).Layers;
            int to = index + (direction < 0 ? -1 : 1);
            if (index < 0 || index >= l.Count || to < 0 || to >= l.Count) return index;
            var t = l[index]; l[index] = l[to]; l[to] = t;
            return to;
        }

        /// <summary>Aplica una sección del catálogo a un vector; devuelve los avisos.</summary>
        public List<string> ApplyCatalog(FirmCatalog catalog, MaterialLibrary library, string code, int side, int vector)
        {
            return CatFile.Apply(catalog, code, library, Vec(side, vector), Section.FirmThickness);
        }

        /// <summary>Aplica una sección del catálogo a todos los vectores de ese tipo de los dos lados; devuelve los avisos (sin repetir).</summary>
        public List<string> ApplyCatalogToKind(FirmCatalog catalog, MaterialLibrary library, string code, PlatformKind kind)
        {
            var w = new List<string>();
            foreach (var v in Section.Left.Concat(Section.Right).Where(x => x.Kind == kind))
                foreach (string m in CatFile.Apply(catalog, code, library, v, Section.FirmThickness)) if (!w.Contains(m)) w.Add(m);
            return w;
        }

        /// <summary>Mensaje de error de las capas actuales (RF-2) o null si son válidas.</summary>
        public string Check()
        {
            try { PavementCheck.Validate(Section); return null; }
            catch (ArgumentException ex) { return ex.Message; }
        }

        /// <summary>Guarda el .ITSEC (en <paramref name="path"/> o donde se abrió); deja una copia .BAK si existía. Falla si las capas no son válidas.</summary>
        public string Save(string path = null)
        {
            string err = Check();
            if (err != null) throw new InvalidOperationException(err);
            string full = System.IO.Path.GetFullPath((path ?? Path ?? "").Trim());
            if (string.IsNullOrEmpty(path ?? Path)) throw new FormatException("Indique el fichero .ITSEC.");
            if (File.Exists(full)) File.Copy(full, System.IO.Path.ChangeExtension(full, ".BAK"), true);
            SectionFile.Write(full, Section);
            Path = full;
            return full;
        }
    }
}
