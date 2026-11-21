using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Grupo de puntos: un nombre y los nombres de punto que lo forman.</summary>
    public class PointGroup
    {
        public string Name = "";
        public List<string> Points = new List<string>();
    }

    /// <summary>
    /// Grupos de puntos de un dibujo (spec 021, RF-6). Como en el programa de referencia (§25.1), un grupo guarda los <b>nombres</b> de sus puntos y no
    /// marca los puntos. Este modelo no depende del CAD: el CAD lo guarda como registros de texto (<see cref="ToRecords"/>).
    /// </summary>
    public class PointGroups
    {
        public List<PointGroup> Items = new List<PointGroup>();
        public List<string> Warnings = new List<string>();

        static readonly StringComparer Cmp = StringComparer.OrdinalIgnoreCase;

        public PointGroup Find(string name)
        {
            return Items.FirstOrDefault(g => Cmp.Equals(g.Name, (name ?? "").Trim()));
        }

        /// <summary>Crea el grupo o sustituye sus puntos. El nombre no puede estar vacío ni repetirse (sin distinguir mayúsculas).</summary>
        public bool TrySet(string name, IEnumerable<string> pointNames, out string error)
        {
            error = null;
            string n = (name ?? "").Trim();
            if (n.Length == 0) { error = "El grupo necesita un nombre."; return false; }
            var pts = new List<string>();
            var seen = new HashSet<string>(Cmp);
            foreach (string p in pointNames ?? new string[0])
                if (!string.IsNullOrEmpty(p) && seen.Add(p)) pts.Add(p);
            var g = Find(n);
            if (g == null) Items.Add(g = new PointGroup { Name = n });
            g.Points = pts;
            return true;
        }

        /// <summary>Crea un grupo nuevo; falla si ya existe uno con ese nombre.</summary>
        public bool TryCreate(string name, IEnumerable<string> pointNames, out string error)
        {
            if (Find(name) != null) { error = "Ya existe un grupo llamado '" + (name ?? "").Trim() + "'."; return false; }
            return TrySet(name, pointNames, out error);
        }

        public bool Remove(string name)
        {
            var g = Find(name);
            return g != null && Items.Remove(g);
        }

        public bool TryRename(string oldName, string newName, out string error)
        {
            error = null;
            var g = Find(oldName);
            if (g == null) { error = "No existe el grupo '" + oldName + "'."; return false; }
            string n = (newName ?? "").Trim();
            if (n.Length == 0) { error = "El grupo necesita un nombre."; return false; }
            var other = Find(n);
            if (other != null && other != g) { error = "Ya existe un grupo llamado '" + n + "'."; return false; }
            g.Name = n;
            return true;
        }

        /// <summary>Nombres de punto de un grupo (para <see cref="PointQuery.GroupNames"/>); <c>null</c> si no existe.</summary>
        public ISet<string> NamesOf(string group)
        {
            var g = Find(group);
            return g == null ? null : new HashSet<string>(g.Points, Cmp);
        }

        /// <summary>
        /// Expande el texto de «Puntos» del grupo (lista y rangos: <c>5-35, 40</c>) a los nombres de los puntos que existen
        /// (los rangos solo dan los puntos existentes, como «Comprobar» de el programa de referencia).
        /// </summary>
        public static List<string> Expand(string spec, IEnumerable<EditPoint> existing, List<string> warnings = null)
        {
            if (string.IsNullOrWhiteSpace(spec)) return new List<string>();
            return new PointQuery { Numbers = spec }.Apply(existing, warnings).Select(p => p.Name).Distinct(Cmp).ToList();
        }

        /// <summary>Texto de los puntos de un grupo como lo muestra el programa de referencia: <c>5, 15, 25, 35</c>.</summary>
        public static string Describe(PointGroup g)
        {
            return string.Join(", ", PointNames.Sort(g.Points.Select(n => new EditPoint { Name = n })).Select(p => p.Name));
        }

        /// <summary>Renumeración: cambia los nombres de punto de todos los grupos (los que no están en el mapa no cambian).</summary>
        public int RenamePoints(IDictionary<string, string> map)
        {
            int changed = 0;
            var lookup = new Dictionary<string, string>(Cmp);
            foreach (var kv in map) lookup[kv.Key] = kv.Value;
            foreach (var g in Items)
            {
                var res = new List<string>();
                var seen = new HashSet<string>(Cmp);
                foreach (string p in g.Points)
                {
                    string nw;
                    if (lookup.TryGetValue(p, out nw) && nw != p) { changed++; } else nw = p;
                    if (seen.Add(nw)) res.Add(nw);
                }
                g.Points = res;
            }
            return changed;
        }

        /// <summary>Borrado de puntos: los quita de todos los grupos. Devuelve cuántas pertenencias se han quitado.</summary>
        public int RemovePoints(IEnumerable<string> erased)
        {
            var gone = new HashSet<string>(erased ?? new string[0], Cmp);
            int n = 0;
            foreach (var g in Items)
                n += g.Points.RemoveAll(p => gone.Contains(p));
            return n;
        }

        // ------------------------------------------------------------- Registros de texto (para el diccionario del dibujo)

        /// <summary>Un registro por grupo: el primer elemento es el nombre y los demás los nombres de punto.</summary>
        public List<List<string>> ToRecords()
        {
            return Items.Select(g => new[] { g.Name }.Concat(g.Points).ToList()).ToList();
        }

        public static PointGroups FromRecords(IEnumerable<IList<string>> records)
        {
            var res = new PointGroups();
            foreach (var rec in records ?? new IList<string>[0])
            {
                if (rec == null || rec.Count == 0 || string.IsNullOrWhiteSpace(rec[0])) { res.Warnings.Add("Registro de grupo sin nombre: se ignora."); continue; }
                string err;
                if (res.Find(rec[0]) != null) { res.Warnings.Add("Grupo repetido '" + rec[0] + "': se ignora el segundo."); continue; }
                res.TrySet(rec[0], rec.Skip(1), out err);
            }
            return res;
        }
    }
}
