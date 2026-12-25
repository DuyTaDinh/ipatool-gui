using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using IpaToolGui.Models;

namespace IpaToolGui.Services
{
    /// <summary>Public iTunes Lookup API: icons, screenshots, ratings and store links (no login needed).</summary>
    public static class Itunes
    {
        private static readonly HttpClient Http = CreateClient();

        private static HttpClient CreateClient()
        {
            var c = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            c.DefaultRequestHeaders.UserAgent.ParseAdd("IpaToolGui/1.0");
            return c;
        }

        private static string Entity(string platform) => platform == "macos" ? "&entity=macSoftware" : "";

        private static async Task<List<Dictionary<string, object>>> Query(string query, string country)
        {
            var url = $"https://itunes.apple.com/lookup?{query}&country={Uri.EscapeDataString(country ?? "us")}";
            var json = await Http.GetStringAsync(url);
            return Json.ParseObject(json).Objects("results").Where(r => r.Long("trackId") > 0).ToList();
        }

        /// <summary>Fills store metadata for every item (store country first, then US as fallback).</summary>
        public static async Task EnrichAsync(IList<AppItem> items, string country)
        {
            try
            {
                foreach (var c in new[] { country, "us" }.Distinct())
                {
                    var pending = items.Where(i => i.Id > 0 && !i.HasStoreInfo).ToList();
                    if (pending.Count == 0) return;
                    foreach (var group in pending.GroupBy(i => i.Platform == "macos"))
                    {
                        foreach (var chunk in Chunk(group.ToList(), 150))
                        {
                            var ids = string.Join(",", chunk.Select(i => i.Id).Distinct());
                            var results = await Query("id=" + ids + Entity(group.Key ? "macos" : ""), c);
                            foreach (var r in results)
                                foreach (var item in chunk.Where(i => i.Id == r.Long("trackId")))
                                    Apply(item, r);
                        }
                    }
                }

                // Every lookup answered and none knows these apps. The lookup only covers iPhone/iPad and Mac, so its
                // silence says nothing about an Apple TV, Watch or Vision Pro app.
                foreach (var item in items.Where(i => i.Id > 0 && !i.HasStoreInfo && (i.Platform == "macos" || AppStatus.IsDeviceApp(i))))
                {
                    item.NotListedIn = (country ?? "us").ToUpperInvariant();
                    item.RefreshAll();
                }
            }
            catch
            {
                // metadata is a nice-to-have
            }
        }

        /// <summary>
        /// Keyword search through the public iTunes Search API. Used when `ipatool search` fails
        /// (e.g. ipatool 2.8.1 can no longer resolve the account's storefront). Returns null for
        /// platforms the public API can't filter (Apple TV, Watch, Vision Pro).
        /// </summary>
        public static async Task<List<AppItem>> SearchAsync(string term, string country, string platform, int limit)
        {
            string entity;
            switch (platform ?? "")
            {
                case "": entity = "software"; break;
                case "macos": entity = "macSoftware"; break;
                default: return null;
            }

            var url = "https://itunes.apple.com/search?media=software" +
                      $"&entity={entity}&term={Uri.EscapeDataString(term)}" +
                      $"&country={Uri.EscapeDataString(country ?? "us")}&limit={Math.Max(1, Math.Min(limit, 200))}";
            var json = await Http.GetStringAsync(url);
            return Json.ParseObject(json).Objects("results")
                .Where(r => r.Long("trackId") > 0)
                .Select(r =>
                {
                    var item = new AppItem { Platform = platform };
                    Apply(item, r);
                    return item;
                })
                .ToList();
        }

        /// <summary>Top free iPhone apps in a country, in chart order. Empty when the chart can't be read.</summary>
        public static async Task<List<AppItem>> TopChartsAsync(string country, int limit)
        {
            try
            {
                var json = await Http.GetStringAsync("https://itunes.apple.com/WebObjects/MZStoreServices.woa/ws/charts?g=36&name=FreeApplications" +
                                                     $"&cc={Uri.EscapeDataString(country ?? "us")}&limit={limit}");
                var items = Json.ParseObject(json).Strings("resultIds")
                    .Select(s => long.TryParse(s, out var id) ? id : 0).Where(id => id > 0)
                    .Select(id => new AppItem { Id = id }).ToList();
                await EnrichAsync(items, country);
                return items.Where(i => i.HasStoreInfo).ToList();
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                return new List<AppItem>();
            }
        }

        public static async Task<AppItem> LookupBundleAsync(string bundleId, string country, string platform)
        {
            foreach (var c in new[] { country, "us" }.Distinct())
            {
                try
                {
                    var r = (await Query("bundleId=" + Uri.EscapeDataString(bundleId) + Entity(platform), c)).FirstOrDefault();
                    if (r != null)
                    {
                        var item = new AppItem { Platform = platform };
                        Apply(item, r);
                        return item;
                    }
                }
                catch
                {
                    // try next country
                }
            }
            return null;
        }

        public static async Task<AppItem> LookupIdAsync(long id, string country, string platform)
        {
            var item = new AppItem { Id = id, Platform = platform };
            await EnrichAsync(new[] { item }, country);
            return item.HasStoreInfo ? item : null;
        }

        public static void Apply(AppItem item, Dictionary<string, object> r)
        {
            if (item.Id == 0) item.Id = r.Long("trackId");
            if (string.IsNullOrEmpty(item.BundleId)) item.BundleId = r.Str("bundleId");
            if (string.IsNullOrWhiteSpace(item.Name)) item.Name = r.Str("trackName");
            item.StoreVersion = r.Str("version");
            if (string.IsNullOrEmpty(item.Version)) item.Version = item.StoreVersion;
            if (item.Price <= 0) item.Price = r.Dbl("price");
            item.FormattedPrice = r.Str("formattedPrice");
            item.Seller = r.Str("sellerName") ?? r.Str("artistName");
            item.Genre = r.Str("primaryGenreName");
            item.SizeBytes = r.Long("fileSizeBytes");
            item.Rating = r.Dbl("averageUserRating");
            item.RatingCount = r.Long("userRatingCount");
            item.MinOs = r.Str("minimumOsVersion");
            item.ContentRating = r.Str("trackContentRating") ?? r.Str("contentAdvisoryRating");
            item.StoreUrl = r.Str("trackViewUrl");
            item.Description = r.Str("description");
            item.ReleaseNotes = r.Str("releaseNotes");
            item.CurrentVersionDate = r.Date("currentVersionReleaseDate");
            item.ReleaseDate = r.Date("releaseDate");

            var shots = r.Strings("screenshotUrls").ToList();
            if (shots.Count == 0) shots = r.Strings("ipadScreenshotUrls").ToList();
            if (shots.Count == 0) shots = r.Strings("appletvScreenshotUrls").ToList();
            item.Screenshots = shots;

            item.LargeIconUrl = r.Str("artworkUrl512") ?? r.Str("artworkUrl100");
            item.SetIcon(r.Str("artworkUrl100") ?? r.Str("artworkUrl512") ?? r.Str("artworkUrl60"));
            // Found without asking for Mac software: there is no iPhone version, so treat it as the Mac app it is.
            if (item.Platform.Length == 0 && r.Str("kind") == "mac-software") item.Platform = "macos";
            item.HasStoreInfo = true;
            item.NotListedIn = null;
            item.RefreshAll();
        }

        // Countries with an App Store (Apple's availability list). The first ones match the UI languages.
        private static readonly string[] PinnedStores = { "US", "VN", "CN", "HK", "TW", "JP", "KR", "TR", "RU", "GB" };
        private static readonly string[] AllStores = (
            "AE AF AG AI AL AM AO AR AT AU AZ BA BB BD BE BF BG BH BJ BM BN BO BR BS BT BW BY BZ CA CD CG CH CI CL CM CN CO CR " +
            "CV CY CZ DE DK DM DO DZ EC EE EG ES FI FJ FM FR GA GB GD GE GH GM GR GT GW GY HK HN HR HU ID IE IL IN IQ IS IT JM " +
            "JO JP KE KG KH KN KR KW KY KZ LA LB LC LK LR LT LU LV LY MA MD ME MG MK ML MM MN MO MR MS MT MU MV MW MX MY MZ NA " +
            "NE NG NI NL NO NP NR NZ OM PA PE PG PH PK PL PT PW PY QA RO RS RU RW SA SB SC SE SG SI SK SL SN SR ST SV SZ TC TD " +
            "TH TJ TM TN TO TR TT TW TZ UA UG US UY UZ VC VE VG VN VU XK YE ZA ZM ZW").Split(' ');

        /// <summary>App Store countries for the pickers: common ones first, then the rest by code.</summary>
        public static List<StoreCountry> Stores(string current)
        {
            var codes = PinnedStores.Concat(AllStores.OrderBy(c => c)).ToList();
            var cur = (current ?? "").ToUpperInvariant();
            if (cur.Length == 2 && !codes.Contains(cur)) codes.Insert(0, cur);
            return codes.Distinct().Select(c => new StoreCountry(c)).ToList();
        }

        private static IEnumerable<List<T>> Chunk<T>(List<T> list, int size)
        {
            for (int i = 0; i < list.Count; i += size)
                yield return list.GetRange(i, Math.Min(size, list.Count - i));
        }
    }
}
