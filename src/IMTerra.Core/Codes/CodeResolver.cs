using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>
    /// Interpreta los códigos de los puntos frente a una BDC guardando el resultado por texto de código, de modo que miles de puntos con
    /// los mismos códigos no repiten la búsqueda (spec 010, RF-16). Las partes devueltas se comparten: no se modifican.
    /// </summary>
    public class CodeResolver
    {
        readonly IList<CodeEntry> _table;
        readonly CodeSuffixes _suffixes;
        readonly bool _prefixes;
        readonly Dictionary<string, List<PointCodePart>> _cache = new Dictionary<string, List<PointCodePart>>(StringComparer.Ordinal);
        static readonly List<PointCodePart> None = new List<PointCodePart>();

        public CodeResolver(IList<CodeEntry> table, CodeSuffixes suffixes, bool usePrefixes)
        {
            _table = table; _suffixes = suffixes ?? new CodeSuffixes(); _prefixes = usePrefixes;
        }

        public CodeSuffixes Suffixes => _suffixes;

        public List<PointCodePart> Resolve(string pointCode)
        {
            if (string.IsNullOrWhiteSpace(pointCode)) return None;
            if (!_cache.TryGetValue(pointCode, out var parts))
                _cache[pointCode] = parts = CodeMatcher.Resolve(pointCode, _table, _suffixes, _prefixes);
            return parts;
        }
    }
}
