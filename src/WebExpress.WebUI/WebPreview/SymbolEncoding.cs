namespace WebExpress.WebUI.WebPreview
{
    /// <summary>
    /// The characters behind the symbol fonts of office files, whose code points mean something
    /// else in every other font.
    /// </summary>
    internal static class SymbolEncoding
    {
        /// <summary>
        /// The characters of the font Symbol from code 0x20 to 0x7E.
        /// </summary>
        private const string SymbolLow = " !∀#∃%&∋()∗+,−./0123456789:;<=>?≅ΑΒΧΔΕΦΓΗΙϑΚΛΜΝΟΠΘΡΣΤΥςΩΞΨΖ[∴]⊥_‾αβχδεφγηιϕκλμνοπθρστυϖωξψζ{|}∼";

        /// <summary>
        /// The characters of the font Symbol from code 0xA0 to 0xFE.
        /// </summary>
        private const string SymbolHigh = "€ϒ′≤⁄∞ƒ♣♦♥♠↔←↑→↓°±″≥×∝∂•÷≠≡≈…⏐⎯↵ℵℑℜ℘⊗⊕∅∩∪⊃⊇⊄⊂⊆∈∉∠∇®©™∏√⋅¬∧∨⇔⇐⇑⇒⇓◊〈®©™∑⎛⎜⎝⎡⎢⎣⎧⎨⎩⎪\u00A0〉∫⌠⎮⌡⎞⎟⎠⎤⎥⎦⎫⎬⎭";

        /// <summary>
        /// Returns the character of a code of the font Symbol.
        /// </summary>
        /// <param name="code">The code.</param>
        /// <returns>The character.</returns>
        public static char Symbol(char code)
        {
            return code is >= ' ' and <= '~' ? SymbolLow[code - 0x20]
                : code is >= '\u00A0' and <= '\u00FE' ? SymbolHigh[code - 0xA0]
                : code;
        }

        /// <summary>
        /// Returns the character of a code of the font Wingdings, as far as bullets and check
        /// marks use it; any other code becomes a bullet.
        /// </summary>
        /// <param name="code">The code.</param>
        /// <returns>The character.</returns>
        public static char Wingdings(char code)
        {
            return (int)code switch
            {
                0x20 => ' ',
                0x21 => '✏',
                0x22 => '✂',
                0x28 => '☎',
                0x2A => '✉',
                0x4A => '☺',
                0x4C => '☹',
                0x6C => '●',
                0x6D => '❍',
                0x6E => '■',
                0x6F => '□',
                0x71 => '❑',
                0x72 => '❒',
                0x73 => '⬧',
                0x74 => '⧫',
                0x75 => '◆',
                0x76 => '❖',
                0x77 => '⬥',
                0x9F => '•',
                0xA1 => '○',
                0xA7 => '▪',
                0xA8 => '◻',
                0xD8 => '➢',
                0xDF => '←',
                0xE0 => '→',
                0xE1 => '↑',
                0xE2 => '↓',
                0xE8 => '➔',
                0xF0 => '⇨',
                0xFB => '✗',
                0xFC => '✓',
                0xFD => '☒',
                0xFE => '☑',
                > 0xFF => code,
                _ => '•'
            };
        }

        /// <summary>
        /// Returns the character of a code of the font MT Extra, which the equation editor draws
        /// dots and accents with.
        /// </summary>
        /// <param name="code">The code.</param>
        /// <returns>The character.</returns>
        public static char MathExtra(char code)
        {
            return code switch
            {
                'K' => '…',
                'L' => '⋯',
                'M' => '⋮',
                'N' => '⋰',
                'O' => '⋱',
                'h' => 'ℏ',
                'l' => 'ℓ',
                'r' => '\u20D7',
                'm' => '∓',
                'o' => '∘',
                'p' => '≺',
                'f' => '≻',
                _ => code
            };
        }
    }
}
