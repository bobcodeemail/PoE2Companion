using System.Collections.ObjectModel;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoE2Companion.Core.Models;
using PoE2Companion.Core.Services;

namespace PoE2Companion.App.ViewModels;

public sealed record IncomingSocialOfferVm(
    SocialInboxMessage Msg,
    string KindBadge,
    string Headline,
    string ItemSummary,
    string AccentHex,
    string AcceptLabel,
    bool IsBattleChallenge);

public sealed partial class MainViewModel
{
    // =========================================================================
    // LIVE FRIEND-TO-FRIEND ITEM TRADING & PvP LOOT POOL BATTLES
    // =========================================================================
    [ObservableProperty] private string _selectedSocialTargetCode = string.Empty;
    [ObservableProperty] private string _selectedSocialTargetName = "Select a friend on the Leaderboard";
    [ObservableProperty] private bool _hasSelectedSocialTarget;
    [ObservableProperty] private CaseRolledItem? _selectedSocialOfferItem;
    [ObservableProperty] private string _socialActionStatus = "Click 🤝 Trade or ⚔ Battle on any friend in the Leaderboard to send an item or start a PvP Loot Pool Battle!";
    [ObservableProperty] private string _socialActionStatusColorHex = "#38E8FF";
    [ObservableProperty] private string _incomingOffersHeader = "📬 Incoming Trades & Battles (0)";

    public ObservableCollection<CaseRolledItem> SocialSelectableInventory { get; } = [];
    public ObservableCollection<IncomingSocialOfferVm> IncomingSocialOffers { get; } = [];

    private readonly HashSet<string> _processedSocialIds = new(StringComparer.OrdinalIgnoreCase);
    private bool _isPollingSocialInbox;

    private static string BuildSocialInboxTopic(string friendCode)
    {
        var clean = new string(friendCode.Trim().ToUpperInvariant().Where(c => char.IsLetterOrDigit(c) || c == '-').ToArray());
        return $"poe2comp-inbox-v1-{clean}";
    }

    private void InitializeSocialInbox(UserProfileState prof)
    {
        _processedSocialIds.Clear();
        if (prof.ProcessedSocialMessageIds is not null)
        {
            foreach (var id in prof.ProcessedSocialMessageIds.TakeLast(400))
                if (!string.IsNullOrWhiteSpace(id)) _processedSocialIds.Add(id);
        }
        RefreshSocialSelectableInventory();
        _ = PollSocialInboxAsync();
    }

    private List<string> ExportProcessedSocialIds() =>
        _processedSocialIds.TakeLast(400).ToList();

    private void RefreshSocialSelectableInventory()
    {
        SocialSelectableInventory.Clear();
        foreach (var item in CaseInventory.Where(i => !IsModifierCaseItemLocked(i)).OrderByDescending(i => i.ValueUsd).Take(50))
            SocialSelectableInventory.Add(item);

        if (SelectedSocialOfferItem is null || !CaseInventory.Contains(SelectedSocialOfferItem))
            SelectedSocialOfferItem = SocialSelectableInventory.FirstOrDefault();
    }

    private static async Task<bool> PostSocialMessageAsync(SocialInboxMessage msg)
    {
        try
        {
            var json = JsonSerializer.Serialize(msg, CloudFriendsJsonOpts);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            var resp = await CloudFriendsHttp.PostAsync($"https://ntfy.sh/{BuildSocialInboxTopic(msg.ToCode)}", content);
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    [RelayCommand]
    private void SelectFriendForSocial(LeaderboardRowVm? row)
    {
        if (row is null || row.IsSelf)
        {
            SocialActionStatus = "Select a friend (not yourself) to Trade or Battle!";
            SocialActionStatusColorHex = "#FACC15";
            return;
        }

        SelectedSocialTargetCode = row.FriendCode;
        SelectedSocialTargetName = $"{row.DisplayName} ({row.FriendCode})";
        HasSelectedSocialTarget = true;
        RefreshSocialSelectableInventory();
        SocialActionStatus = $"Selected {row.DisplayName}! Pick an item below to 🤝 Send Trade or ⚔ Challenge to a PvP Loot Pool Battle.";
        SocialActionStatusColorHex = "#38E8FF";
    }

    [RelayCommand]
    private async Task SendTradeItemToFriendAsync()
    {
        if (!HasSelectedSocialTarget || string.IsNullOrWhiteSpace(SelectedSocialTargetCode))
        {
            SocialActionStatus = "Click 🤝 Trade / ⚔ Battle on a friend first!";
            SocialActionStatusColorHex = "#FACC15";
            return;
        }

        var item = SelectedSocialOfferItem;
        if (item is null || !CaseInventory.Contains(item) || IsModifierCaseItemLocked(item))
        {
            SocialActionStatus = "Select an available item from your Inventory to send.";
            SocialActionStatusColorHex = "#F87171";
            return;
        }

        // Remove from sender's inventory immediately (anti-duplication escrow)
        CaseInventory.Remove(item);
        RefreshSocialSelectableInventory();
        RefreshCaseKpis();

        var msg = new SocialInboxMessage(
            Guid.NewGuid().ToString("N")[..12],
            "TradeOffer",
            _myFriendCode,
            string.IsNullOrWhiteSpace(ProfileDisplayName) ? "Exile" : ProfileDisplayName.Trim(),
            SelectedSocialTargetCode,
            DateTimeOffset.UtcNow,
            PrimaryItem: item);

        bool sent = await PostSocialMessageAsync(msg);
        if (!sent)
        {
            // Rollback cleanly if network failed
            CaseInventory.Insert(0, item);
            RefreshSocialSelectableInventory();
            RefreshCaseKpis();
            SocialActionStatus = "Could not reach live trade relay — item safely returned to your Inventory.";
            SocialActionStatusColorHex = "#F87171";
            return;
        }

        SocialActionStatus = $"🤝 Sent {item.DisplayTitle} ({item.ValueDisplay}) to {SelectedSocialTargetName}! They will receive it in their Leaderboard Inbox.";
        SocialActionStatusColorHex = "#4ADE80";
        _caseAudio.PlaySlotWin();
        SaveCaseSimState();
    }

    [RelayCommand]
    private async Task SendBattleChallengeAsync()
    {
        if (!HasSelectedSocialTarget || string.IsNullOrWhiteSpace(SelectedSocialTargetCode))
        {
            SocialActionStatus = "Click 🤝 Trade / ⚔ Battle on a friend first!";
            SocialActionStatusColorHex = "#FACC15";
            return;
        }

        var item = SelectedSocialOfferItem;
        if (item is null || !CaseInventory.Contains(item) || IsModifierCaseItemLocked(item))
        {
            SocialActionStatus = "Select an item from your Inventory to wager in the PvP Loot Pool Battle!";
            SocialActionStatusColorHex = "#F87171";
            return;
        }

        // Escrow item immediately
        CaseInventory.Remove(item);
        RefreshSocialSelectableInventory();
        RefreshCaseKpis();

        var msg = new SocialInboxMessage(
            Guid.NewGuid().ToString("N")[..12],
            "BattleChallenge",
            _myFriendCode,
            string.IsNullOrWhiteSpace(ProfileDisplayName) ? "Exile" : ProfileDisplayName.Trim(),
            SelectedSocialTargetCode,
            DateTimeOffset.UtcNow,
            PrimaryItem: item);

        bool sent = await PostSocialMessageAsync(msg);
        if (!sent)
        {
            CaseInventory.Insert(0, item);
            RefreshSocialSelectableInventory();
            RefreshCaseKpis();
            SocialActionStatus = "Could not reach live battle relay — item safely returned to your Inventory.";
            SocialActionStatusColorHex = "#F87171";
            return;
        }

        SocialActionStatus = $"⚔ Sent PvP Loot Pool Battle Challenge to {SelectedSocialTargetName} wagering {item.DisplayTitle} ({item.ValueDisplay})! Waiting for them to accept...";
        SocialActionStatusColorHex = "#FACC15";
        _caseAudio.PlayUnlock();
        SaveCaseSimState();
    }

    [RelayCommand]
    private async Task CheckSocialInboxNowAsync()
    {
        await PollSocialInboxAsync(showFeedback: true);
    }

    private async Task PollSocialInboxAsync(bool showFeedback = false)
    {
        if (_isPollingSocialInbox || string.IsNullOrWhiteSpace(_myFriendCode)) return;
        _isPollingSocialInbox = true;
        try
        {
            var url = $"https://ntfy.sh/{BuildSocialInboxTopic(_myFriendCode)}/json?poll=1&since=12h";
            var text = await CloudFriendsHttp.GetStringAsync(url);
            if (string.IsNullOrWhiteSpace(text))
            {
                if (showFeedback)
                {
                    SocialActionStatus = "Inbox checked — no new trades or battles yet.";
                    SocialActionStatusColorHex = "#94A3B8";
                }
                return;
            }

            var newMessages = new List<SocialInboxMessage>();
            foreach (var rawLine in text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                try
                {
                    using var doc = JsonDocument.Parse(rawLine);
                    if (doc.RootElement.TryGetProperty("event", out var ev) && ev.GetString() == "message"
                        && doc.RootElement.TryGetProperty("message", out var mProp))
                    {
                        var payload = mProp.GetString();
                        if (string.IsNullOrWhiteSpace(payload)) continue;
                        var parsed = JsonSerializer.Deserialize<SocialInboxMessage>(payload, CloudFriendsJsonOpts);
                        if (parsed is not null && !string.IsNullOrWhiteSpace(parsed.MessageId) && !_processedSocialIds.Contains(parsed.MessageId))
                            newMessages.Add(parsed);
                    }
                }
                catch { }
            }

            if (newMessages.Count == 0)
            {
                if (showFeedback)
                {
                    SocialActionStatus = "Inbox up to date — no new trades or battle results.";
                    SocialActionStatusColorHex = "#94A3B8";
                }
                return;
            }

            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                bool stateChanged = false;
                foreach (var msg in newMessages)
                {
                    if (_processedSocialIds.Contains(msg.MessageId)) continue;

                    if (msg.Type is "TradeReturn" or "BattleDecline")
                    {
                        _processedSocialIds.Add(msg.MessageId);
                        if (msg.PrimaryItem is not null)
                        {
                            AddResolvedSocialItem(msg.PrimaryItem);
                            SocialActionStatus = $"↩ {msg.FromName} declined — {msg.PrimaryItem.DisplayTitle} returned safely to your Inventory.";
                            SocialActionStatusColorHex = "#FACC15";
                            stateChanged = true;
                        }
                    }
                    else if (msg.Type == "BattleResult")
                    {
                        _processedSocialIds.Add(msg.MessageId);
                        bool iWon = string.Equals(msg.WinnerCode, _myFriendCode, StringComparison.OrdinalIgnoreCase);
                        if (iWon)
                        {
                            if (msg.PrimaryItem is not null) AddResolvedSocialItem(msg.PrimaryItem);
                            if (msg.SecondaryItem is not null) AddResolvedSocialItem(msg.SecondaryItem);
                            SocialActionStatus = $"🏆 PvP LOOT POOL VICTORY vs {msg.FromName}! Won BOTH items ({msg.PrimaryItem?.DisplayTitle} + {msg.SecondaryItem?.DisplayTitle})!";
                            SocialActionStatusColorHex = "#4ADE80";
                            _caseAudio.PlaySlotWin();
                        }
                        else
                        {
                            SocialActionStatus = $"💥 PvP Loot Pool Battle vs {msg.FromName}: {msg.WinnerName} won the pot ({msg.Note}).";
                            SocialActionStatusColorHex = "#F87171";
                        }
                        stateChanged = true;
                    }
                    else if (msg.Type is "TradeOffer" or "BattleChallenge")
                    {
                        if (IncomingSocialOffers.Any(o => o.Msg.MessageId == msg.MessageId)) continue;
                        bool isBattle = msg.Type == "BattleChallenge";
                        IncomingSocialOffers.Add(new IncomingSocialOfferVm(
                            msg,
                            isBattle ? "⚔ PvP BATTLE" : "🤝 TRADE",
                            isBattle
                                ? $"{msg.FromName} challenged you to a Loot Pool Battle!"
                                : $"{msg.FromName} sent you an item!",
                            msg.PrimaryItem is not null
                                ? $"{msg.PrimaryItem.DisplayTitle} ({msg.PrimaryItem.ValueDisplay})"
                                : "Unknown item",
                            isBattle ? "#F59E0B" : "#4ADE80",
                            isBattle ? "⚔ Accept & Roll Battle" : "✅ Accept Item",
                            isBattle));
                    }
                }

                IncomingOffersHeader = $"📬 Incoming Trades & Battles ({IncomingSocialOffers.Count})";
                if (stateChanged)
                {
                    RefreshSocialSelectableInventory();
                    RefreshCaseKpis();
                    SaveCaseSimState();
                }
            });
        }
        catch { }
        finally
        {
            _isPollingSocialInbox = false;
        }
    }

    private void AddResolvedSocialItem(CaseRolledItem item)
    {
        var img = CaseSkinImageCatalog.ResolveImageUrl(item.Item.Weapon, item.Item.SkinName) ?? item.ImageUrl;
        var resolved = item with { ImageUrl = img };
        CaseInventory.Insert(0, resolved);
        while (CaseInventory.Count > MaxStoredInventoryItems)
            CaseInventory.RemoveAt(CaseInventory.Count - 1);
        RecordProfileLifetimePull(resolved);
        RecordCollectionBookPull(resolved);
    }

    [RelayCommand]
    private async Task AcceptSocialOfferAsync(IncomingSocialOfferVm? offer)
    {
        if (offer is null || _processedSocialIds.Contains(offer.Msg.MessageId)) return;

        if (!offer.IsBattleChallenge)
        {
            _processedSocialIds.Add(offer.Msg.MessageId);
            IncomingSocialOffers.Remove(offer);
            IncomingOffersHeader = $"📬 Incoming Trades & Battles ({IncomingSocialOffers.Count})";

            if (offer.Msg.PrimaryItem is not null)
            {
                AddResolvedSocialItem(offer.Msg.PrimaryItem);
                SocialActionStatus = $"✅ Accepted trade from {offer.Msg.FromName}! Added {offer.Msg.PrimaryItem.DisplayTitle} ({offer.Msg.PrimaryItem.ValueDisplay}) to Inventory.";
                SocialActionStatusColorHex = "#4ADE80";
                _caseAudio.PlaySlotWin();
            }

            RefreshSocialSelectableInventory();
            RefreshCaseKpis();
            SaveCaseSimState();
            return;
        }

        // PvP Loot Pool Battle Acceptance: requires selecting an item to stake!
        var myItem = SelectedSocialOfferItem;
        if (myItem is null || !CaseInventory.Contains(myItem) || IsModifierCaseItemLocked(myItem))
        {
            SocialActionStatus = "Pick an item from your Inventory selector above to wager against your friend's item!";
            SocialActionStatusColorHex = "#FACC15";
            return;
        }

        var theirItem = offer.Msg.PrimaryItem;
        if (theirItem is null) return;

        _processedSocialIds.Add(offer.Msg.MessageId);
        IncomingSocialOffers.Remove(offer);
        IncomingOffersHeader = $"📬 Incoming Trades & Battles ({IncomingSocialOffers.Count})";

        // Remove our staked item
        CaseInventory.Remove(myItem);

        // Proportional odds clamped strictly to 20%–80% so every PvP battle stays thrilling!
        double myVal = Math.Max(1.0, myItem.ValueUsd);
        double theirVal = Math.Max(1.0, theirItem.ValueUsd);
        double myWinChance = Math.Clamp(myVal / (myVal + theirVal), 0.20, 0.80);
        bool iWon = _caseRng.NextDouble() < myWinChance;

        string myName = string.IsNullOrWhiteSpace(ProfileDisplayName) ? "Exile" : ProfileDisplayName.Trim();
        if (iWon)
        {
            AddResolvedSocialItem(theirItem);
            AddResolvedSocialItem(myItem);
            SocialActionStatus = $"🏆 PvP BATTLE VICTORY ({myWinChance * 100:0.#}% odds)! You beat {offer.Msg.FromName} and won BOTH {theirItem.DisplayTitle} + {myItem.DisplayTitle}!";
            SocialActionStatusColorHex = "#4ADE80";
            _caseAudio.PlaySlotWin();
        }
        else
        {
            SocialActionStatus = $"💥 PvP BATTLE LOST ({myWinChance * 100:0.#}% odds)! {offer.Msg.FromName} won both {myItem.DisplayTitle} & {theirItem.DisplayTitle}!";
            SocialActionStatusColorHex = "#F87171";
            _caseAudio.PlayReveal(CaseItemRarity.MilSpec, CaseItemVariant.Normal);
        }

        // Send battle result back to challenger (with both items if challenger won!)
        var resultMsg = new SocialInboxMessage(
            Guid.NewGuid().ToString("N")[..12],
            "BattleResult",
            _myFriendCode,
            myName,
            offer.Msg.FromCode,
            DateTimeOffset.UtcNow,
            PrimaryItem: iWon ? null : theirItem,
            SecondaryItem: iWon ? null : myItem,
            WinnerCode: iWon ? _myFriendCode : offer.Msg.FromCode,
            WinnerName: iWon ? myName : offer.Msg.FromName,
            Note: $"Pot {ProfileTitleDefinition.FormatCompactUsd(myVal + theirVal)}");

        _ = PostSocialMessageAsync(resultMsg);
        RefreshSocialSelectableInventory();
        RefreshCaseKpis();
        SaveCaseSimState();
    }

    [RelayCommand]
    private async Task DeclineSocialOfferAsync(IncomingSocialOfferVm? offer)
    {
        if (offer is null || _processedSocialIds.Contains(offer.Msg.MessageId)) return;

        _processedSocialIds.Add(offer.Msg.MessageId);
        IncomingSocialOffers.Remove(offer);
        IncomingOffersHeader = $"📬 Incoming Trades & Battles ({IncomingSocialOffers.Count})";

        var returnMsg = new SocialInboxMessage(
            Guid.NewGuid().ToString("N")[..12],
            offer.IsBattleChallenge ? "BattleDecline" : "TradeReturn",
            _myFriendCode,
            string.IsNullOrWhiteSpace(ProfileDisplayName) ? "Exile" : ProfileDisplayName.Trim(),
            offer.Msg.FromCode,
            DateTimeOffset.UtcNow,
            PrimaryItem: offer.Msg.PrimaryItem);

        await PostSocialMessageAsync(returnMsg);
        SocialActionStatus = $"❌ Declined {(offer.IsBattleChallenge ? "Battle Challenge" : "Trade")} from {offer.Msg.FromName} — their item was safely returned.";
        SocialActionStatusColorHex = "#94A3B8";
        SaveCaseSimState();
    }
}
