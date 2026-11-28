using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Vertedero (recibe material) o zona de acopio (da material): nombre, posición respecto al eje y volumen (spec 044, RF-4) [REF cap. 17 p. 563; APP §60].</summary>
    public sealed class MassSite
    {
        public string Name = "";
        /// <summary>P.K. de la proyección sobre el eje y distancia al eje (desplazamiento, m).</summary>
        public double Pk, Offset;
        /// <summary>Capacidad del vertedero o disponibilidad inicial del acopio (m³) y lo que queda ahora.</summary>
        public double Capacity, Available;
    }

    /// <summary>Tabla de costes de transporte (spec 044, RF-5): pares (distancia en m, coste de 1 m³ por km) [APP §60, `dmasas.dat`].</summary>
    public sealed class CostTable
    {
        public readonly List<double[]> Nodes = new List<double[]>();

        /// <summary>La de el programa de referencia (`Config\es\Secciones\dmasas.dat`).</summary>
        public static CostTable Default()
        {
            var t = new CostTable();
            double[][] d = { new[] { 1000.0, 0.72 }, new[] { 2000.0, 0.75 }, new[] { 3000.0, 0.82 }, new[] { 4000.0, 0.91 }, new[] { 5000.0, 1.12 }, new[] { 10000.0, 1.92 }, new[] { 20000.0, 2.97 }, new[] { 50000.0, 3.96 } };
            t.Nodes.AddRange(d);
            return t;
        }

        /// <summary>
        /// Tarifa para una distancia: la del nodo más alto que no la supera y la del primero si es menor que todos; no se interpola
        /// (con 1 167,5 m sale 0,72 y no 0,725) [APP §60].
        /// </summary>
        public double Rate(double distance)
        {
            if (Nodes.Count == 0) throw new InvalidOperationException("La tabla de costes está vacía.");
            var sorted = Nodes.OrderBy(n => n[0]).ToList();
            double rate = sorted[0][1];
            foreach (var n in sorted) if (n[0] <= distance + 1e-9) rate = n[1];
            return rate;
        }
    }

    /// <summary>Un movimiento de tierras: origen, destino, distancia, volumen y coste (spec 044, RF-6).</summary>
    public sealed class MassMove
    {
        public int Id;
        public string From = "", To = "";
        public double Distance, Volume, Cost;
        /// <summary>Nombre del bloque (o acopio) que cede y del que recibe, para devolver los volúmenes al borrarlo.</summary>
        public string FromKind = "", ToKind = "";
        public string Summary = "";
    }

    /// <summary>Error de una regla del diagrama de masas (mensajes como los de el programa de referencia, en castellano).</summary>
    public class MassException : Exception
    {
        public MassException(string message) : base(message) { }
    }

    /// <summary>
    /// Estado del diagrama de masas (spec 044, RF-4 a RF-6): bloques, vertederos, acopios, tabla de costes y movimientos, con la regla observada
    /// en el programa de referencia [APP §60]: <b>distancia = |P.K. del centro del bloque − P.K. del destino| + desplazamiento</b> y
    /// <b>coste = volumen × distancia ÷ 1 000 × tarifa</b>.
    /// </summary>
    public sealed class MassModel
    {
        public readonly List<MassBlock> Blocks = new List<MassBlock>();
        public readonly List<MassSite> Dumps = new List<MassSite>(), Stocks = new List<MassSite>();
        public CostTable Costs = CostTable.Default();
        public readonly List<MassMove> Moves = new List<MassMove>();
        /// <summary>Intervalo de P.K. del eje (los vertederos y acopios deben proyectar dentro).</summary>
        public double PkMin, PkMax = double.MaxValue;

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public MassModel() { }
        public MassModel(IEnumerable<MassBlock> blocks, double pkMin, double pkMax) { Blocks.AddRange(blocks); PkMin = pkMin; PkMax = pkMax; }

        MassBlock Block(string name, bool? cut)
        {
            var b = Blocks.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
            if (b == null) throw new MassException("No existe el bloque «" + name + "».");
            if (cut.HasValue && b.IsCut != cut.Value) throw new MassException("El bloque «" + b.Name + "» es de " + (b.IsCut ? "desmonte" : "terraplén") + ".");
            return b;
        }

        /// <summary>Valida y añade un vertedero (<paramref name="dump"/> = verdadero) o un acopio; el volumen disponible empieza igual que la capacidad.</summary>
        public MassSite AddSite(bool dump, string name, double pk, double offset, double capacity)
        {
            string kind = dump ? "vertedero" : "acopio";
            if (string.IsNullOrWhiteSpace(name)) throw new MassException("El nombre del " + kind + " no es correcto.");
            if (Dumps.Concat(Stocks).Any(s => string.Equals(s.Name, name.Trim(), StringComparison.OrdinalIgnoreCase))) throw new MassException("Ya existe un " + kind + " o acopio con el nombre «" + name.Trim() + "».");
            if (double.IsNaN(pk) || pk < PkMin - 1e-9 || pk > PkMax + 1e-9) throw new MassException("La posición del " + kind + " no proyecta sobre el eje.");
            if (double.IsNaN(offset) || double.IsInfinity(offset)) throw new MassException("La distancia del " + kind + " no es correcta.");
            if (!(capacity > 0)) throw new MassException(dump ? "La capacidad del vertedero no es correcta." : "El volumen del acopio no es correcto.");
            var s = new MassSite { Name = name.Trim(), Pk = pk, Offset = offset, Capacity = capacity, Available = capacity };
            (dump ? Dumps : Stocks).Add(s);
            return s;
        }

        /// <summary>Quita un vertedero o acopio que no tenga movimientos (si los tiene hay que borrarlos antes).</summary>
        public void RemoveSite(bool dump, string name)
        {
            var s = Site(dump, name);
            if (Moves.Any(m => (m.ToKind == "vertedero" && dump && m.To == s.Name) || (m.FromKind == "acopio" && !dump && m.From == s.Name)))
                throw new MassException("El " + (dump ? "vertedero" : "acopio") + " «" + s.Name + "» tiene movimientos: bórrelos antes.");
            (dump ? Dumps : Stocks).Remove(s);
        }

        /// <summary>Vuelve a calcular el coste de los movimientos con la tabla de costes actual (la distancia y el volumen no cambian).</summary>
        public void Recalculate()
        {
            foreach (var m in Moves) m.Cost = m.Volume * (m.Distance / 1000.0) * Costs.Rate(m.Distance);
        }

        MassSite Site(bool dump, string name)
        {
            var s = (dump ? Dumps : Stocks).FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
            if (s == null) throw new MassException("No existe el " + (dump ? "vertedero" : "acopio") + " «" + name + "».");
            return s;
        }

        MassMove Add(string from, string to, string fromKind, string toKind, double distance, double volume, string summary)
        {
            var m = new MassMove { Id = Moves.Count == 0 ? 1 : Moves.Max(x => x.Id) + 1, From = from, To = to, FromKind = fromKind, ToKind = toKind, Distance = distance, Volume = volume };
            m.Cost = volume * (distance / 1000.0) * Costs.Rate(distance);
            m.Summary = summary.Replace("{COST}", m.Cost.ToString("0.00", Inv));
            Moves.Add(m);
            return m;
        }

        /// <summary>Desmonte → vertedero: se lleva todo lo que queda del bloque que quepa en el vertedero [APP §60].</summary>
        public MassMove ToDump(string cutBlock, string dump)
        {
            var b = Block(cutBlock, true); var d = Site(true, dump);
            if (b.Remaining <= 1e-9) throw new MassException("No existen terrenos de tipo Tierra para mover");
            if (d.Available <= 1e-9) throw new MassException("El vertedero no tiene espacio disponible");
            double v = Math.Min(b.Remaining, d.Available);
            double dist = Math.Abs(b.Center - d.Pk) + Math.Abs(d.Offset);
            b.Remaining -= v; d.Available -= v;
            return Add(b.Name, d.Name, "bloque", "vertedero", dist, v,
                "Movimiento desde " + b.Name + " a " + d.Name + ".\nEn Desmonte quedan: " + b.Remaining.ToString("0.000", Inv) + " m3.\nEn Vertedero queda: " + d.Available.ToString("0.000", Inv)
                + " m3.\nVolumen transportado: " + v.ToString("0.000", Inv) + " m3.\nDistancia transporte: " + dist.ToString("0.000", Inv) + " m.\nCoste Transporte: {COST} euros.");
        }

        /// <summary>Acopio → terraplén: se toma del acopio lo que falta en el bloque o lo que hay.</summary>
        public MassMove FromStock(string stock, string fillBlock)
        {
            var s = Site(false, stock); var b = Block(fillBlock, false);
            if (s.Available <= 1e-9) throw new MassException("El acopio no tiene material disponible");
            if (b.Remaining <= 1e-9) throw new MassException("El bloque de terraplén no necesita más material");
            double v = Math.Min(b.Remaining, s.Available);
            double dist = Math.Abs(b.Center - s.Pk) + Math.Abs(s.Offset);
            b.Remaining -= v; s.Available -= v;
            return Add(s.Name, b.Name, "acopio", "bloque", dist, v,
                "Movimiento desde " + s.Name + " a " + b.Name + ".\nEn Acopio quedan: " + s.Available.ToString("0.000", Inv) + " m3.\nEn Terraplén faltan: " + b.Remaining.ToString("0.000", Inv)
                + " m3.\nVolumen transportado: " + v.ToString("0.000", Inv) + " m3.\nDistancia transporte: " + dist.ToString("0.000", Inv) + " m.\nCoste Transporte: {COST} euros.");
        }

        /// <summary>Desmonte → terraplén (compensar): el menor de lo que queda del bloque de desmonte y lo que falta en el de terraplén; distancia de centro a centro (sin observar en el programa de referencia).</summary>
        public MassMove Compensate(string cutBlock, string fillBlock)
        {
            var c = Block(cutBlock, true); var f = Block(fillBlock, false);
            if (c.Remaining <= 1e-9) throw new MassException("No existen terrenos de tipo Tierra para mover");
            if (f.Remaining <= 1e-9) throw new MassException("El bloque de terraplén no necesita más material");
            double v = Math.Min(c.Remaining, f.Remaining);
            double dist = Math.Abs(c.Center - f.Center);
            c.Remaining -= v; f.Remaining -= v;
            return Add(c.Name, f.Name, "bloque", "bloque", dist, v,
                "Movimiento desde " + c.Name + " a " + f.Name + ".\nEn Desmonte quedan: " + c.Remaining.ToString("0.000", Inv) + " m3.\nEn Terraplén faltan: " + f.Remaining.ToString("0.000", Inv)
                + " m3.\nVolumen transportado: " + v.ToString("0.000", Inv) + " m3.\nDistancia transporte: " + dist.ToString("0.000", Inv) + " m.\nCoste Transporte: {COST} euros.");
        }

        void Restore(MassMove m)
        {
            Func<string, MassBlock> blk = n => Blocks.FirstOrDefault(x => x.Name == n);
            if (m.FromKind == "bloque") { var b = blk(m.From); if (b != null) b.Remaining += m.Volume; }
            if (m.ToKind == "bloque") { var b = blk(m.To); if (b != null) b.Remaining += m.Volume; }
            if (m.ToKind == "vertedero") { var s = Dumps.FirstOrDefault(x => x.Name == m.To); if (s != null) s.Available += m.Volume; }
            if (m.FromKind == "acopio") { var s = Stocks.FirstOrDefault(x => x.Name == m.From); if (s != null) s.Available += m.Volume; }
        }

        /// <summary>Borra un movimiento y devuelve los volúmenes. Falso si no existe.</summary>
        public bool Remove(int id)
        {
            var m = Moves.FirstOrDefault(x => x.Id == id);
            if (m == null) return false;
            Restore(m);
            Moves.Remove(m);
            return true;
        }

        /// <summary>«Borrar Todo»: deja el movimiento de tierras como estaba.</summary>
        public void Clear()
        {
            foreach (var m in Moves.ToList()) Restore(m);
            Moves.Clear();
        }

        /// <summary>Volumen y coste totales y distancia media ponderada por el volumen (pie del listado de movimientos).</summary>
        public void Totals(out double volume, out double cost, out double meanDistance)
        {
            volume = Moves.Sum(m => m.Volume); cost = Moves.Sum(m => m.Cost);
            meanDistance = volume > 0 ? Moves.Sum(m => m.Volume * m.Distance) / volume : 0;
        }
    }
}
