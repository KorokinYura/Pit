using System;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using UnityEditor;

namespace Pit.Tests.Content
{
    /// <summary>The shipped credits: whole rows, whose addresses a browser opens safely.</summary>
    public sealed class CreditsContentTests
    {
        public const string CreditsPath = "Assets/_Pit/Content/Credits.asset";

        [Test]
        public void EveryRow_IsWhole_ItsAddressesHttps()
        {
            var rows = AssetDatabase.LoadAssetAtPath<CreditsAsset>(CreditsPath).Rows;

            Assert.That(rows, Is.Not.Empty);
            foreach (var row in rows)
            {
                Assert.That(new[] { row.Title, row.Author, row.License }.All(text => text.Length > 0 && text == text.Trim()), Is.True, $"'{row.Title}': its title, author and license");
                foreach (string address in new[] { row.LicenseUrl, row.SourceUrl })
                {
                    Assert.That(Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps, Is.True, $"'{row.Title}': '{address}'");
                }
            }
        }

        /// <summary>As its LICENSE.md says.</summary>
        [Test]
        public void InterfaceFont_IsTheFirstRow()
        {
            var font = AssetDatabase.LoadAssetAtPath<CreditsAsset>(CreditsPath).Rows[0];

            Assert.That((font.Title, font.Author, font.License), Is.EqualTo(("Ark Pixel Font", "TakWolf", "SIL Open Font License 1.1")));
            Assert.That((font.LicenseUrl, font.SourceUrl), Is.EqualTo(("https://openfontlicense.org", "https://github.com/TakWolf/ark-pixel-font")));
        }
    }
}
