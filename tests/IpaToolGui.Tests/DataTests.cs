using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using IpaToolGui.Models;
using IpaToolGui.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace IpaToolGui.Tests
{
    [TestClass]
    public class DataTests
    {
        [TestMethod]
        public void Purchase_cache_round_trips_per_account_and_platform()
        {
            var dir = Path.Combine(Path.GetTempPath(), "ipatoolgui-" + Guid.NewGuid().ToString("N"));
            try
            {
                var date = new DateTime(2024, 3, 1, 8, 0, 0, DateTimeKind.Utc);
                PurchaseCache.Save(dir, "Me@Example.com", "", new[] { new AppItem { Id = 7, BundleId = "a.b", Name = "Ứng dụng", PurchaseDate = date, Platforms = new List<string> { "iphone" } } });

                var app = PurchaseCache.Load(dir, "me@example.com ", "").Apps.Single().ToAppItem();
                Assert.AreEqual("Ứng dụng", app.Name);
                Assert.AreEqual(date, app.PurchaseDate);
                Assert.AreEqual("iphone", app.Platforms.Single());
                Assert.IsNull(PurchaseCache.Load(dir, "me@example.com", "macos"));
                Assert.IsNull(PurchaseCache.Load(dir, "other@example.com", ""));
                Assert.IsFalse(Directory.GetFiles(dir).Any(f => f.IndexOf("example", StringComparison.OrdinalIgnoreCase) >= 0), "the file name must not show the email");

                File.WriteAllText(PurchaseCache.FilePath(dir, "me@example.com", ""), "{ broken");
                Assert.IsNull(PurchaseCache.Load(dir, "me@example.com", ""));
            }
            finally { Directory.Delete(dir, true); }
        }

        [TestMethod]
        public void Merge_only_fills_gaps()
        {
            var removed = new AppItem { Id = 1 };
            var listed = new AppItem { Id = 2, Name = "New name" };
            PurchaseCache.Merge(new[] { removed, listed }, new[] { new PurchaseEntry { Id = 1, Name = "Old game" }, new PurchaseEntry { Id = 2, Name = "Old name", Seller = "Dev" } });
            Assert.AreEqual("Old game", removed.Name);
            Assert.AreEqual("New name", listed.Name);
            Assert.AreEqual("Dev", listed.Seller);
        }

        [TestMethod]
        public void Plist_reads_values_and_ignores_text_around_it()
        {
            var d = Plist.ParseDictionary("WARNING: x\n<?xml version=\"1.0\"?>\n<!DOCTYPE plist PUBLIC \"a\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">" +
                "<plist version=\"1.0\"><dict><key>N</key><integer>5</integer><key>S</key><string>a &amp; b</string><key>B</key><true/>" +
                "<key>L</key><array><dict><key>X</key><string>y</string></dict></array></dict></plist>\n");
            Assert.AreEqual(5, d.Long("N"));
            Assert.AreEqual("a & b", d.Str("S"));
            Assert.AreEqual(true, d.Bool("B"));
            Assert.AreEqual("y", d.Objects("L").Single().Str("X"));
            Assert.IsNull(Plist.Parse("ERROR: no device"));
            Assert.IsNull(Plist.Parse("<plist><dict></plist>"));
        }

        [TestMethod]
        public void Every_language_has_the_same_keys_and_placeholders()
        {
            var tables = Loc.Languages.ToDictionary(l => l.Code, l =>
            {
                using (var r = new StreamReader(typeof(Loc).Assembly.GetManifestResourceStream("lang." + l.Code + ".json")))
                    return Json.Deserialize<Dictionary<string, string>>(r.ReadToEnd());
            });
            string Holes(string s) => string.Join(",", Regex.Matches(s, @"\{\d\}").Cast<Match>().Select(m => m.Value).Distinct().OrderBy(x => x));
            foreach (var t in tables)
            {
                CollectionAssert.AreEquivalent(tables["en"].Keys, t.Value.Keys, t.Key);
                foreach (var k in tables["en"].Keys) Assert.AreEqual(Holes(tables["en"][k]), Holes(t.Value[k]), t.Key + "/" + k);
            }
        }

        [TestMethod]
        public void The_log_counts_owned_apps_instead_of_naming_them()
        {
            var line = IpaTool.Describe(Json.ParseObject("{\"level\":\"info\",\"totalCount\":2,\"apps\":[{\"name\":\"Private App\"},{\"name\":\"Other\"}],\"externalVersionIdentifiers\":[\"1\",\"2\"]}"));
            Assert.AreEqual("INF  totalCount=2  apps=[2 items]  externalVersionIdentifiers=[\"1\",\"2\"]", line);
        }

        [DataTestMethod]
        [DataRow("invalid credentials", "err_credentials")]
        [DataRow("invalid or expired 2FA code", "err_2fa_fresh")]
        [DataRow("apple did not complete verification; try a fresh 2FA code", "err_2fa_fresh")]
        public void New_ipatool_errors_have_a_friendly_text(string error, string key)
        {
            Loc.Instance.SetLanguage("en");
            StringAssert.StartsWith(Errors.Friendly(error), Loc.T(key));
        }
    }
}
