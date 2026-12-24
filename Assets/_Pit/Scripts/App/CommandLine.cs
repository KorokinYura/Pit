using System;
using System.Collections.Generic;

namespace Pit.App
{
    /// <summary>The arguments the program was started with, for the flags that take a value.</summary>
    public readonly struct CommandLine
    {
        private readonly IReadOnlyList<string> _arguments;

        public CommandLine(IReadOnlyList<string> arguments)
        {
            _arguments = arguments;
        }

        /// <summary>The argument after the first <paramref name="flag"/>; null when there is no such flag, or its value is missing or blank.</summary>
        public string? ValueAfter(string flag)
        {
            for (int i = 0; i < _arguments.Count - 1; i++)
            {
                if (string.Equals(_arguments[i], flag, StringComparison.Ordinal))
                {
                    return string.IsNullOrWhiteSpace(_arguments[i + 1]) ? null : _arguments[i + 1];
                }
            }

            return null;
        }
    }
}
