using System.Text.RegularExpressions;
using Voidstrap.Models.Entities;
using Voidstrap.Utility;

namespace Voidstrap.Integrations;

internal enum TestGameAddStatus
{
    Added,
    AlreadyPublic,
    NoAccess,
    NotFound,
    InvalidLink,
    NotSignedIn,
    Unavailable,
}

internal static class RobloxTestGames
{
    private const string LOG_IDENT = "RobloxTestGames";

    private const int BatchSize = 50;

    private const int GroupPageSize = 50;

    private const int MaxGroupPages = 2;

    private const int MaxGroups = 100;

    private const int MaxCandidates = 1000;

    private const int MaxHistoryEntries = 500;

    private const int GroupConcurrency = 4;

    private const int OwnerRank = 255;

    private const long MaximumStoreBytes = 4L * 1024 * 1024;

    private const long MaximumHistoryBytes = 16L * 1024 * 1024;

    private static readonly TimeSpan FreshFor = TimeSpan.FromMinutes(10);

    private static readonly TimeSpan IncompleteFreshFor = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan BatchDelay = TimeSpan.FromMilliseconds(350);

    private static readonly TimeSpan LongestRetryDelay = TimeSpan.FromSeconds(10);

    private static readonly SemaphoreSlim ScanGate = new(1, 1);

    private static readonly object Sync = new();

    private static readonly Regex PlacePattern = new(
        @"(?:/games/|place_?id\W{1,4})(\d{3,18})(?![\w-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    );

    private static readonly Regex UniversePattern = new(
        @"(?:universe_?id\W{1,4}|game_details\?gameId=)(\d{3,18})(?![\w-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    );

    private static StoreData? _store;

    internal delegate Task<RobloxApiResponse> Request(string url, bool signedIn, CancellationToken token);

    public sealed class TestGame
    {
        public long UniverseId { get; set; }
        public long PlaceId { get; set; }
        public string Name { get; set; } = "";
        public string CreatorName { get; set; } = "";
        public DateTime? Updated { get; set; }
        public string IconUrl { get; set; } = "";
    }

    public sealed class StoreData
    {
        public long UserId { get; set; }
        public DateTime CheckedUtc { get; set; }
        public bool Complete { get; set; }
        public List<TestGame> Games { get; set; } = [];
        public List<long> Added { get; set; } = [];
    }

    internal sealed record Universe(TestGame Game, bool IsPublic, long OwnerUserId);

    public sealed record ScanResult(List<TestGame> Games, bool SignedIn, bool Complete);

    public sealed record AddResult(TestGameAddStatus Status, string Name);

    internal sealed class FoundIds
    {
        public HashSet<long> Universes { get; } = [];
        public HashSet<long> Places { get; } = [];
    }

    private sealed class Progress
    {
        public bool Complete { get; set; } = true;
    }

    private static string StorePath => Path.Combine(Paths.Library, "TestGames.json");

    public static async Task<List<TestGame>> ReadCachedAsync(CancellationToken token)
    {
        long userId = await RobloxBadges.GetSignedInUserIdAsync(token).ConfigureAwait(false);
        return userId > 0 ? StoreFor(userId).Games : [];
    }

    public static async Task<ScanResult> ScanAsync(bool force, CancellationToken token)
    {
        long userId = await RobloxBadges.GetSignedInUserIdAsync(token).ConfigureAwait(false);
        if (userId <= 0)
            return new ScanResult([], false, true);

        await ScanGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            StoreData store = StoreFor(userId);
            if (!force && DateTime.UtcNow - store.CheckedUtc < (store.Complete ? FreshFor : IncompleteFreshFor))
                return new ScanResult(store.Games, true, store.Complete);

            List<long> known = await ReadKnownUniversesAsync(token).ConfigureAwait(false);
            ScanResult result = await FindAsync(userId, store.Games, store.Added, known, SendAsync, token).ConfigureAwait(false);
            await FillIconsAsync(result.Games, token).ConfigureAwait(false);
            if (await RobloxBadges.GetSignedInUserIdAsync(token).ConfigureAwait(false) != userId)
                return new ScanResult([], true, false);
            lock (Sync)
            {
                StoreData current = StoreFor(userId);
                current.Games = result.Games;
                current.Complete = result.Complete;
                current.CheckedUtc = DateTime.UtcNow;
                Save(current);
            }
            App.Logger.WriteLine(LOG_IDENT, result.Games.Count + " test game(s) found, complete: " + result.Complete);
            return result;
        }
        finally
        {
            ScanGate.Release();
        }
    }

    public static async Task<AddResult> AddAsync(string text, CancellationToken token)
    {
        long userId = await RobloxBadges.GetSignedInUserIdAsync(token).ConfigureAwait(false);
        if (userId <= 0)
            return new AddResult(TestGameAddStatus.NotSignedIn, "");

        FoundIds ids = ReadLink(text);
        if (ids.Universes.Count == 0 && ids.Places.Count == 0 && TryReadShareLink(text, out string code, out string type))
        {
            string body = JsonSerializer.Serialize(new { linkId = code, linkType = type });
            RobloxAuthedResult resolved = await RobloxAuthedClient
                .PostJsonAsync("https://apis.roblox.com/sharelinks/v1/resolve-link", body, token)
                .ConfigureAwait(false);
            if (!resolved.Succeeded)
                return new AddResult(
                    resolved.Status == RobloxAuthedStatus.NotFound ? TestGameAddStatus.NotFound : TestGameAddStatus.Unavailable,
                    ""
                );
            ids = CollectIds(resolved.Body);
        }
        if (ids.Universes.Count == 0 && ids.Places.Count == 0)
            return new AddResult(TestGameAddStatus.InvalidLink, "");

        List<long> universes = await ResolveAsync(ids, token).ConfigureAwait(false);
        if (universes.Count == 0)
            return new AddResult(TestGameAddStatus.NotFound, "");

        await ScanGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            (TestGameAddStatus status, TestGame? game) = await CheckAsync(universes[0], SendAsync, token).ConfigureAwait(false);
            if (game == null || status is not (TestGameAddStatus.Added or TestGameAddStatus.NoAccess))
                return new AddResult(status, game?.Name ?? "");
            if (status == TestGameAddStatus.Added)
                await FillIconsAsync([game], token).ConfigureAwait(false);
            lock (Sync)
            {
                StoreData store = StoreFor(userId);
                if (!store.Added.Contains(game.UniverseId))
                    store.Added.Add(game.UniverseId);
                List<TestGame> games = store.Games.Where(entry => entry.UniverseId != game.UniverseId).ToList();
                if (status == TestGameAddStatus.Added)
                    games.Add(game);
                store.Games = Sorted(games);
                Save(store);
            }
            return new AddResult(status, game.Name);
        }
        finally
        {
            ScanGate.Release();
        }
    }

    internal static async Task<ScanResult> FindAsync(
        long userId,
        IReadOnlyList<TestGame> previous,
        IReadOnlyList<long> added,
        IReadOnlyList<long> known,
        Request send,
        CancellationToken token
    )
    {
        Progress progress = new();
        Task<List<long>> notifications = FromNotificationsAsync(send, progress, token);
        Task<List<long>> favorites = FromFavoritesAsync(userId, send, progress, token);
        Task<List<long>> groups = FromGroupsAsync(userId, send, progress, token);
        await Task.WhenAll(notifications, favorites, groups).ConfigureAwait(false);

        List<long> all = previous
            .Select(static game => game.UniverseId)
            .Concat(added)
            .Concat(await notifications.ConfigureAwait(false))
            .Concat(known)
            .Concat(await favorites.ConfigureAwait(false))
            .Concat(await groups.ConfigureAwait(false))
            .Where(static id => id > 0)
            .Distinct()
            .ToList();
        List<long> candidates = all.Take(MaxCandidates).ToList();
        if (all.Count > candidates.Count)
            App.Logger?.WriteLine(LOG_IDENT, "Only the first " + candidates.Count + " of " + all.Count + " games are checked");

        Dictionary<long, Universe> universes = await FetchUniversesAsync(candidates, send, progress, token).ConfigureAwait(false);
        HashSet<long> kept = added.ToHashSet();
        List<long> hidden = candidates
            .Where(id =>
                universes.TryGetValue(id, out Universe? universe) && !universe.IsPublic && (universe.OwnerUserId != userId || kept.Contains(id))
            )
            .ToList();
        Dictionary<long, bool> access = await FetchAccessAsync(hidden, send, progress, token).ConfigureAwait(false);

        List<TestGame> games = hidden.Where(id => access.GetValueOrDefault(id)).Select(id => universes[id].Game).ToList();
        HashSet<long> unanswered = candidates.Where(id => !universes.ContainsKey(id)).Concat(hidden.Where(id => !access.ContainsKey(id))).ToHashSet();
        if (!progress.Complete)
            games.AddRange(previous.Where(game => unanswered.Contains(game.UniverseId)));
        foreach (TestGame game in games.Where(static game => game.IconUrl.Length == 0))
            game.IconUrl = previous.FirstOrDefault(entry => entry.UniverseId == game.UniverseId)?.IconUrl ?? "";
        return new ScanResult(Sorted(games), true, progress.Complete);
    }

    internal static async Task<(TestGameAddStatus Status, TestGame? Game)> CheckAsync(long universeId, Request send, CancellationToken token)
    {
        Progress progress = new();
        Dictionary<long, Universe> universes = await FetchUniversesAsync([universeId], send, progress, token).ConfigureAwait(false);
        if (!universes.TryGetValue(universeId, out Universe? universe))
            return (progress.Complete ? TestGameAddStatus.NotFound : TestGameAddStatus.Unavailable, null);
        if (universe.IsPublic)
            return (TestGameAddStatus.AlreadyPublic, universe.Game);
        Dictionary<long, bool> access = await FetchAccessAsync([universeId], send, progress, token).ConfigureAwait(false);
        if (!access.TryGetValue(universeId, out bool allowed))
            return (TestGameAddStatus.Unavailable, universe.Game);
        return (allowed ? TestGameAddStatus.Added : TestGameAddStatus.NoAccess, universe.Game);
    }

    internal static FoundIds ReadLink(string text)
    {
        string clean = text.Trim();
        FoundIds ids = new();
        if (clean.Length is >= 3 and <= 18 && clean.All(char.IsAsciiDigit) && long.TryParse(clean, out long placeId))
            ids.Places.Add(placeId);
        else
            CollectFromText(clean, ids);
        return ids;
    }

    internal static bool TryReadShareLink(string text, out string code, out string type)
    {
        code = "";
        type = "";
        string clean = text.Trim();
        if (!clean.Contains("://", StringComparison.Ordinal))
            clean = "https://" + clean;
        if (
            !Uri.TryCreate(clean, UriKind.Absolute, out Uri? uri)
            || !(uri.Host.Equals("roblox.com", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".roblox.com", StringComparison.OrdinalIgnoreCase))
            || !uri.AbsolutePath.Contains("share", StringComparison.OrdinalIgnoreCase)
        )
            return false;
        foreach (string part in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int split = part.IndexOf('=');
            if (split < 1)
                continue;
            string value = Uri.UnescapeDataString(part[(split + 1)..]);
            if (part[..split].Equals("code", StringComparison.OrdinalIgnoreCase))
                code = value;
            else if (part[..split].Equals("type", StringComparison.OrdinalIgnoreCase))
                type = value;
        }
        return IsPlainWord(code) && IsPlainWord(type);
    }

    internal static FoundIds CollectIds(string json)
    {
        FoundIds ids = new();
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            Collect(document.RootElement, "", ids);
        }
        catch (JsonException ex)
        {
            App.Logger?.WriteLine(LOG_IDENT, "Game ids could not be read: " + ex.Message);
        }
        return ids;
    }

    private static bool IsPlainWord(string value) =>
        value.Length is > 0 and <= 128 && value.All(static c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    private static void Collect(JsonElement element, string name, FoundIds ids)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (JsonProperty property in element.EnumerateObject())
                    Collect(property.Value, property.Name, ids);
                break;
            case JsonValueKind.Array:
                foreach (JsonElement item in element.EnumerateArray())
                    Collect(item, name, ids);
                break;
            case JsonValueKind.Number when element.TryGetInt64(out long number):
                AddNamed(name, number, ids);
                break;
            case JsonValueKind.String:
                string text = element.GetString() ?? "";
                if (long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long parsed))
                    AddNamed(name, parsed, ids);
                else
                    CollectFromText(text, ids);
                break;
        }
    }

    private static void AddNamed(string name, long value, FoundIds ids)
    {
        if (value <= 0)
            return;
        if (name.EndsWith("universeId", StringComparison.OrdinalIgnoreCase))
            ids.Universes.Add(value);
        else if (name.EndsWith("placeId", StringComparison.OrdinalIgnoreCase))
            ids.Places.Add(value);
    }

    private static void CollectFromText(string text, FoundIds ids)
    {
        foreach (Match match in UniversePattern.Matches(text))
            ids.Universes.Add(long.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture));
        foreach (Match match in PlacePattern.Matches(text))
            ids.Places.Add(long.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture));
    }

    private static async Task<List<long>> ResolveAsync(FoundIds ids, CancellationToken token)
    {
        List<long> universes = ids.Universes.ToList();
        if (ids.Places.Count == 0)
            return universes;
        await UniverseDetails.ResolvePlacesToUniversesAsync(ids.Places, token).ConfigureAwait(false);
        foreach (long placeId in ids.Places)
        {
            if (UniverseDetails.TryGetUniverseForPlace(placeId, out long universeId) && !universes.Contains(universeId))
                universes.Add(universeId);
        }
        return universes;
    }

    private static async Task<List<long>> FromNotificationsAsync(Request send, Progress progress, CancellationToken token)
    {
        RobloxApiResponse response = await send(
                "https://notifications.roblox.com/v2/stream-notifications/get-recent?startIndex=0&maxRows=100",
                true,
                token
            )
            .ConfigureAwait(false);
        if (!response.Succeeded || response.Body == null)
        {
            progress.Complete = false;
            return [];
        }
        return await ResolveAsync(CollectIds(response.Body), token).ConfigureAwait(false);
    }

    private static async Task<List<long>> FromFavoritesAsync(long userId, Request send, Progress progress, CancellationToken token)
    {
        using JsonDocument? document = Parse(
            await send(
                    "https://games.roblox.com/v2/users/" + Text(userId) + "/favorite/games?accessFilter=1&limit=100&sortOrder=Desc",
                    true,
                    token
                )
                .ConfigureAwait(false),
            progress
        );
        return Items(document).Select(static item => RobloxChat.ReadLong(item, "id")).ToList();
    }

    private static async Task<List<long>> FromGroupsAsync(long userId, Request send, Progress progress, CancellationToken token)
    {
        List<long> groupIds;
        using (
            JsonDocument? document = Parse(
                await send("https://groups.roblox.com/v1/users/" + Text(userId) + "/groups/roles", true, token).ConfigureAwait(false),
                progress
            )
        )
        {
            groupIds = Items(document)
                .Where(static item => RobloxChat.ReadLong(Child(item, "role"), "rank") < OwnerRank)
                .Select(static item => RobloxChat.ReadLong(Child(item, "group"), "id"))
                .Where(static id => id > 0)
                .Take(MaxGroups)
                .ToList();
        }

        using SemaphoreSlim gate = new(GroupConcurrency, GroupConcurrency);
        List<(long Id, DateTime Updated)>[] pages = await Task.WhenAll(
                groupIds.Select(async groupId =>
                {
                    await gate.WaitAsync(token).ConfigureAwait(false);
                    try
                    {
                        return await FetchGroupGamesAsync(groupId, send, progress, token).ConfigureAwait(false);
                    }
                    finally
                    {
                        gate.Release();
                    }
                })
            )
            .ConfigureAwait(false);
        return pages.SelectMany(static page => page).OrderByDescending(static game => game.Updated).Select(static game => game.Id).ToList();
    }

    private static async Task<List<(long Id, DateTime Updated)>> FetchGroupGamesAsync(
        long groupId,
        Request send,
        Progress progress,
        CancellationToken token
    )
    {
        List<(long Id, DateTime Updated)> games = [];
        string cursor = "";
        for (int page = 0; page < MaxGroupPages; page++)
        {
            string url =
                "https://games.roblox.com/v2/groups/"
                + Text(groupId)
                + "/gamesV2?accessFilter=1&limit="
                + GroupPageSize
                + "&sortOrder=Desc"
                + (cursor.Length == 0 ? "" : "&cursor=" + Uri.EscapeDataString(cursor));
            using JsonDocument? document = Parse(await send(url, false, token).ConfigureAwait(false), progress);
            if (document == null)
                break;
            foreach (JsonElement item in Items(document))
                games.Add((RobloxChat.ReadLong(item, "id"), ReadDate(item, "updated") ?? DateTime.MinValue));
            cursor = RobloxChat.ReadString(document.RootElement, "nextPageCursor");
            if (cursor.Length == 0)
                break;
        }
        return games;
    }

    private static async Task<Dictionary<long, Universe>> FetchUniversesAsync(
        IReadOnlyList<long> ids,
        Request send,
        Progress progress,
        CancellationToken token
    )
    {
        Dictionary<long, Universe> universes = [];
        foreach (long[] batch in ids.Chunk(BatchSize))
        {
            string url = "https://develop.roblox.com/v1/universes/multiget?" + string.Join('&', batch.Select(static id => "ids=" + Text(id)));
            using JsonDocument? document = Parse(await send(url, false, token).ConfigureAwait(false), progress);
            foreach (JsonElement item in Items(document))
            {
                long id = RobloxChat.ReadLong(item, "id");
                string privacy = RobloxChat.ReadString(item, "privacyType");
                if (id <= 0 || privacy.Length == 0)
                    continue;
                TestGame game = new()
                {
                    UniverseId = id,
                    PlaceId = RobloxChat.ReadLong(item, "rootPlaceId"),
                    Name = RobloxChat.ReadString(item, "name").Trim(),
                    CreatorName = RobloxChat.ReadString(item, "creatorName").Trim(),
                    Updated = ReadDate(item, "updated"),
                };
                bool ownedByUser = RobloxChat.ReadString(item, "creatorType").Equals("User", StringComparison.OrdinalIgnoreCase);
                universes[id] = new Universe(
                    game,
                    privacy.Equals("Public", StringComparison.OrdinalIgnoreCase),
                    ownedByUser ? RobloxChat.ReadLong(item, "creatorTargetId") : 0
                );
            }
        }
        return universes;
    }

    private static async Task<Dictionary<long, bool>> FetchAccessAsync(
        IReadOnlyList<long> ids,
        Request send,
        Progress progress,
        CancellationToken token
    )
    {
        Dictionary<long, bool> access = [];
        bool first = true;
        foreach (long[] batch in ids.Chunk(BatchSize))
        {
            if (!first)
                await Task.Delay(BatchDelay, token).ConfigureAwait(false);
            first = false;
            string url = "https://games.roblox.com/v1/games/multiget-playability-status?universeIds=" + string.Join(',', batch.Select(Text));
            using JsonDocument? document = Parse(await send(url, true, token).ConfigureAwait(false), progress);
            foreach (JsonElement item in Items(document))
            {
                long id = RobloxChat.ReadLong(item, "universeId");
                if (id > 0)
                    access[id] = IsTrue(item, "isPlayable") || IsTrue(Child(item, "privatePlaytestInfo"), "isPlayable");
            }
        }
        return access;
    }

    private static async Task<List<long>> ReadKnownUniversesAsync(CancellationToken token)
    {
        List<ActivityData> history = [];
        try
        {
            if (File.Exists(Paths.ServerHistory))
                history = JsonFile
                    .Deserialize<List<ActivityData>>(
                        Paths.ServerHistory,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                        MaximumHistoryBytes
                    )
                    .Where(static session => session is not null && session.PlaceId > 0)
                    .OrderByDescending(static session => session.TimeJoined)
                    .Take(MaxHistoryEntries)
                    .ToList();
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine(LOG_IDENT, "The played games could not be read: " + ex.Message);
        }

        FoundIds unresolved = new();
        foreach (ActivityData session in history.Where(static session => session.UniverseId <= 0))
            unresolved.Places.Add(session.PlaceId);
        return history
            .Select(static session => session.UniverseId)
            .Concat(await ResolveAsync(unresolved, token).ConfigureAwait(false))
            .Concat(LibraryStore.Pins.Select(static pin => pin.UniverseId))
            .Concat(PlayTimeStore.Read().Universes.OrderByDescending(static entry => entry.Value.LastPlayed).Select(static entry => entry.Key))
            .Where(static id => id > 0)
            .Distinct()
            .ToList();
    }

    private static async Task FillIconsAsync(List<TestGame> games, CancellationToken token)
    {
        if (games.Count == 0)
            return;
        try
        {
            Dictionary<long, string> icons = await UniverseDetails
                .FetchIconUrlsAsync(games.Select(static game => game.UniverseId), token)
                .ConfigureAwait(false);
            foreach (TestGame game in games)
            {
                if (icons.TryGetValue(game.UniverseId, out string? icon) && !string.IsNullOrEmpty(icon))
                    game.IconUrl = icon;
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine(LOG_IDENT, "Icon fetch failed: " + ex.Message);
        }
    }

    private static async Task<RobloxApiResponse> SendAsync(string url, bool signedIn, CancellationToken token)
    {
        string? cookie = signedIn ? RobloxCookie.Get() : null;
        RobloxApiResponse response = await RobloxCookie.SendGetWithCookieAsync(url, cookie, token).ConfigureAwait(false);
        if (!response.RateLimited)
            return response;
        TimeSpan delay = response.RetryAfter ?? TimeSpan.FromSeconds(3);
        if (delay > LongestRetryDelay)
            return response;
        await Task.Delay(delay, token).ConfigureAwait(false);
        return await RobloxCookie.SendGetWithCookieAsync(url, cookie, token).ConfigureAwait(false);
    }

    private static JsonDocument? Parse(RobloxApiResponse response, Progress progress)
    {
        if (response.Succeeded && !string.IsNullOrEmpty(response.Body))
        {
            try
            {
                return JsonDocument.Parse(response.Body);
            }
            catch (JsonException ex)
            {
                App.Logger?.WriteLine(LOG_IDENT, "A Roblox answer could not be read: " + ex.Message);
            }
        }
        progress.Complete = false;
        return null;
    }

    private static List<JsonElement> Items(JsonDocument? document)
    {
        if (document == null)
            return [];
        JsonElement root = document.RootElement;
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out JsonElement data))
            root = data;
        return root.ValueKind == JsonValueKind.Array ? root.EnumerateArray().ToList() : [];
    }

    private static JsonElement Child(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement child) ? child : default;

    private static bool IsTrue(JsonElement element, string name) => Child(element, name).ValueKind == JsonValueKind.True;

    private static DateTime? ReadDate(JsonElement element, string name) =>
        Child(element, name) is { ValueKind: JsonValueKind.String } value && value.TryGetDateTime(out DateTime date) ? date : null;

    private static string Text(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static List<TestGame> Sorted(IEnumerable<TestGame> games) =>
        games
            .OrderByDescending(static game => game.Updated ?? DateTime.MinValue)
            .ThenBy(static game => game.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    private static StoreData StoreFor(long userId)
    {
        lock (Sync)
        {
            if (_store == null)
            {
                try
                {
                    if (File.Exists(StorePath))
                        _store = JsonFile.Deserialize<StoreData>(StorePath, JsonOptions.Tolerant, MaximumStoreBytes);
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, "The test games could not be read: " + ex.Message);
                }
            }
            if (_store == null || _store.UserId != userId)
                _store = new StoreData { UserId = userId };
            return _store;
        }
    }

    private static void Save(StoreData store)
    {
        try
        {
            JsonFile.SerializeAtomic(StorePath, store, JsonOptions.Indented, false);
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine(LOG_IDENT, "The test games could not be saved: " + ex.Message);
        }
    }
}
