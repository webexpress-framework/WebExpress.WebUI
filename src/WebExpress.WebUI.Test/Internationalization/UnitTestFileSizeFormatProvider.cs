using System.Globalization;
using WebExpress.WebUI.Internationalization;

namespace WebExpress.WebUI.Test.Internationalization
{
    /// <summary>
    /// Tests the file size format: the unit chosen by magnitude and the number of decimals the
    /// format names after its prefix.
    /// </summary>
    public class UnitTestFileSizeFormatProvider
    {
        /// <summary>
        /// The digits after "fs" give the decimals, and plain "fs" keeps the one decimal every
        /// caller was written against. The digits used to be read and then ignored.
        /// </summary>
        [Theory]
        [InlineData("{0:fs}", 1536L, "1.5 kB")]
        [InlineData("{0:fs0}", 1536L, "2 kB")]
        [InlineData("{0:fs2}", 1536L, "1.50 kB")]
        [InlineData("{0:fs3}", 3_355_443L, "3.200 MB")]
        [InlineData("{0:fsx}", 1536L, "1.5 kB")]
        public void PrecisionFollowsTheFormat(string format, long size, string expected)
        {
            // arrange
            var provider = new FileSizeFormatProvider { Culture = CultureInfo.InvariantCulture };

            // act
            var text = string.Format(provider, format, size);

            // validation
            Assert.Equal(expected, text);
        }
    }
}
