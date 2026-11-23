using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Peralte y sobreancho por PK y lado (spec 007, RF-2): bombeo fijo o los .PER y .SOB de el programa de referencia interpolados.</summary>
    public sealed class SectionParameters
    {
        /// <summary>Peralte de el programa de referencia (null = bombeo fijo).</summary>
        public PerDocument Per;
        /// <summary>Sobreancho de el programa de referencia (null = sin sobreancho).</summary>
        public SobDocument Sob;
        /// <summary>Pendiente de los vectores peraltables sin .PER (%, hacia fuera).</summary>
        public double Bombeo = -2;

        public double LeftPercent(double pk) { throw new NotImplementedException(); }
        public double RightPercent(double pk) { throw new NotImplementedException(); }
        public double LeftWidening(double pk) { throw new NotImplementedException(); }
        public double RightWidening(double pk) { throw new NotImplementedException(); }
    }
}
