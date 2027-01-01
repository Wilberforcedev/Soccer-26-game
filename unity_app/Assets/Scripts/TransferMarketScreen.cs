using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static FC2026.RuntimeUI;

namespace FC2026
{
    [Serializable]
    public sealed class TransferListing
    {
        public PlayerData player;
        public string currentClub;
        public int fee;
        public bool isRecommended;
    }

    public sealed class TransferMarketScreen : MonoBehaviour
    {
        [Header("Theme and services")]
        [SerializeField] private FC2026UITheme theme;
        [SerializeField] private CareerManager career;
        [SerializeField] private SquadManager squad;
        [SerializeField] private FootballWorldDatabase worldDatabase;
        [SerializeField] private Canvas canvas;
        [SerializeField] private List<TransferListing> listings = new();

        private readonly List<GameObject> cardObjects = new();
        private Transform cardGrid;
        private TMP_Text detailsTitle;
        private TMP_Text detailsBody;
        private TMP_Text budgetLabel;
        private TMP_Text statusLabel;
        private TransferListing selected;
        private string search = string.Empty;

        private void Start()
        {
            career ??= FindFirstObjectByType<CareerManager>();
            squad ??= FindFirstObjectByType<SquadManager>();
            // Inspector listings take priority. With no listings and no database this
            // screen still shows demo cards, which can mask a missing catalog.
            if (listings.Count == 0)
                listings = worldDatabase != null ? CreateListingsFromDatabase(worldDatabase) : CreateDemoListings();
            BuildScreen();
        }

        public void BuildScreen()
        {
            theme = LoadTheme(theme);
            if (canvas == null)
                canvas = CreateCanvas("Transfer Market Canvas");
            foreach (Transform child in canvas.transform)
                Destroy(child.gameObject);
            var shell = Panel(canvas.transform, "TransferMarketShell", theme.overlay, new Vector2(0, 0), new Vector2(1, 1));
            BuildHeader(shell);
            BuildCardGrid(shell);
            BuildDetails(shell);
            RenderCards();
        }

        private void BuildHeader(GameObject shell)
        {
            var title = Label(shell.transform, "TRANSFER MARKET", 38, theme.heading, TextAlignmentOptions.TopLeft);
            title.rectTransform.anchorMin = new Vector2(0, 1);
            title.rectTransform.anchorMax = new Vector2(0, 1);
            title.rectTransform.pivot = new Vector2(0, 1);
            title.rectTransform.anchoredPosition = new Vector2(theme.pagePadding, -34);
            title.rectTransform.sizeDelta = new Vector2(800, 60);
            var subtitle = Label(shell.transform, "SCOUT THE NEXT STAR FOR YOUR XI", 13, theme.muted, TextAlignmentOptions.TopLeft);
            subtitle.rectTransform.anchorMin = new Vector2(0, 1);
            subtitle.rectTransform.anchorMax = new Vector2(0, 1);
            subtitle.rectTransform.pivot = new Vector2(0, 1);
            subtitle.rectTransform.anchoredPosition = new Vector2(theme.pagePadding, -94);
            subtitle.rectTransform.sizeDelta = new Vector2(600, 28);

            var topRail = Panel(shell.transform, "TopRail", theme.panel, new Vector2(0, 1), new Vector2(1, 1));
            topRail.GetComponent<RectTransform>().offsetMin = new Vector2(theme.pagePadding, -160);
            topRail.GetComponent<RectTransform>().offsetMax = new Vector2(-theme.pagePadding, -112);
            var budget = Label(topRail.transform, $"TRANSFER BUDGET  {FormatMoney(career?.TransferBudget ?? CareerManager.StartingTransferBudget)}", 16, theme.success, TextAlignmentOptions.Left);
            budget.rectTransform.anchorMin = new Vector2(0, 0);
            budget.rectTransform.anchorMax = new Vector2(0, 1);
            budget.rectTransform.sizeDelta = new Vector2(340, 0);
            budget.rectTransform.anchoredPosition = new Vector2(18, 0);
            budgetLabel = budget;
            var searchButton = MarketButton(topRail.transform, "SEARCH PLAYERS", theme.focus, () =>
            {
                search = search.Length == 0 ? "a" : string.Empty;
                RenderCards();
            });
            searchButton.GetComponent<RectTransform>().anchorMin = new Vector2(1, 0);
            searchButton.GetComponent<RectTransform>().anchorMax = new Vector2(1, 1);
            searchButton.GetComponent<RectTransform>().pivot = new Vector2(1, .5f);
            searchButton.GetComponent<RectTransform>().sizeDelta = new Vector2(180, 0);
            searchButton.GetComponent<RectTransform>().anchoredPosition = new Vector2(-16, 0);
        }

        private void BuildCardGrid(GameObject shell)
        {
            var gridPanel = Panel(shell.transform, "CardGridPanel", theme.panelSoft, new Vector2(0, 0), new Vector2(.68f, 1));
            gridPanel.GetComponent<RectTransform>().offsetMin = new Vector2(theme.pagePadding, 90);
            gridPanel.GetComponent<RectTransform>().offsetMax = new Vector2(-12, -188);
            var scroll = gridPanel.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            var viewport = Panel(gridPanel.transform, "Viewport", new Color(0, 0, 0, 0), new Vector2(0, 0), new Vector2(1, 1));
            viewport.GetComponent<RectTransform>().offsetMin = Vector2.zero;
            viewport.GetComponent<RectTransform>().offsetMax = Vector2.zero;
            viewport.AddComponent<RectMask2D>();
            scroll.viewport = viewport.GetComponent<RectTransform>();
            var content = Panel(viewport.transform, "CardGrid", new Color(0, 0, 0, 0), new Vector2(0, 1), new Vector2(1, 1));
            content.GetComponent<RectTransform>().pivot = new Vector2(.5f, 1);
            content.GetComponent<RectTransform>().sizeDelta = new Vector2(0, 440);
            cardGrid = content.transform;
            scroll.content = content.GetComponent<RectTransform>();
            ConfigureCardGrid(content, new Vector2(170, 226), theme.cardGap);
        }

        private void BuildDetails(GameObject shell)
        {
            var details = Panel(shell.transform, "PlayerDetails", theme.panel, new Vector2(.7f, 0), new Vector2(1, 1));
            details.GetComponent<RectTransform>().offsetMin = new Vector2(8, 90);
            details.GetComponent<RectTransform>().offsetMax = new Vector2(-theme.pagePadding, -188);
            detailsTitle = Label(details.transform, "SELECT A PLAYER", 26, theme.heading, TextAlignmentOptions.TopLeft);
            detailsTitle.rectTransform.offsetMin = new Vector2(24, 0);
            detailsTitle.rectTransform.offsetMax = new Vector2(-24, -58);
            detailsTitle.rectTransform.anchorMin = new Vector2(0, 1);
            detailsTitle.rectTransform.anchorMax = new Vector2(1, 1);
            detailsTitle.rectTransform.pivot = new Vector2(.5f, 1);
            detailsBody = Label(details.transform, "Preview a player card to view attributes, role, club, and transfer fee.", 15, theme.body, TextAlignmentOptions.TopLeft);
            detailsBody.rectTransform.offsetMin = new Vector2(24, 90);
            detailsBody.rectTransform.offsetMax = new Vector2(-24, -82);
            detailsBody.rectTransform.anchorMin = new Vector2(0, 0);
            detailsBody.rectTransform.anchorMax = new Vector2(1, 1);
            detailsBody.rectTransform.pivot = new Vector2(.5f, .5f);
            var buy = MarketButton(details.transform, "MAKE OFFER", theme.focus, PurchaseSelected);
            Anchor(buy.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 24), new Vector2(-24, 78));
            statusLabel = Label(shell.transform, "SELECT A PLAYER TO SCOUT", 13, theme.muted, TextAlignmentOptions.Left);
            Anchor(statusLabel.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(theme.pagePadding, 26), new Vector2(-theme.pagePadding, 68));
        }

        private Button MarketButton(Transform parent, string title, Color accent, UnityEngine.Events.UnityAction action)
        {
            var button = CreateButton(theme, parent, title, accent, action, size: 13f);
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(210, 48);
            return button;
        }

        private void RenderCards()
        {
            foreach (var card in cardObjects)
                Destroy(card);
            cardObjects.Clear();
            var filtered = listings.Where(l => string.IsNullOrEmpty(search) || l.player.displayName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            foreach (var listing in filtered)
                cardObjects.Add(CreatePlayerCard(listing));
            if (budgetLabel != null)
                budgetLabel.text = $"TRANSFER BUDGET  {FormatMoney(career?.TransferBudget ?? CareerManager.StartingTransferBudget)}";
        }

        private GameObject CreatePlayerCard(TransferListing listing)
        {
            var card = Panel(cardGrid, listing.player.id, theme.CardTierColor(listing.player.overall), new Vector2(0, 1), new Vector2(0, 1));
            card.GetComponent<RectTransform>().sizeDelta = new Vector2(170, 226);
            MakeClickable(card, () => Select(listing));
            Label(card.transform, listing.player.overall.ToString(), 30, theme.inverse, TextAlignmentOptions.TopLeft).rectTransform.anchoredPosition = new Vector2(14, -12);
            Label(card.transform, listing.player.position.ToString(), 12, theme.inverse, TextAlignmentOptions.TopRight).rectTransform.anchoredPosition = new Vector2(-12, -16);
            var name = Label(card.transform, listing.player.displayName.ToUpperInvariant(), 16, theme.inverse, TextAlignmentOptions.Center);
            Anchor(name.rectTransform, new Vector2(0, .52f), new Vector2(1, .72f), new Vector2(8, 0), new Vector2(-8, 0));
            var club = Label(card.transform, listing.currentClub, 11, theme.inverse, TextAlignmentOptions.Center);
            Anchor(club.rectTransform, new Vector2(0, .4f), new Vector2(1, .52f), new Vector2(6, 0), new Vector2(-6, 0));
            var fee = Label(card.transform, FormatMoney(listing.fee), 14, theme.inverse, TextAlignmentOptions.Bottom);
            Anchor(fee.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(8, 12), new Vector2(-8, 42));
            return card;
        }

        private void Select(TransferListing listing)
        {
            selected = listing;
            detailsTitle.text = listing.player.displayName.ToUpperInvariant();
            detailsBody.text =
                $"{listing.player.position}  •  {listing.currentClub}\n\n" +
                $"OVERALL     {listing.player.overall}\nPACE        {listing.player.pace}\nSHOOTING    {listing.player.shooting}\nPASSING     {listing.player.passing}\nDRIBBLING   {listing.player.dribbling}\nDEFENDING   {listing.player.defending}\nPHYSICALITY {listing.player.physicality}\n\n" +
                $"TRANSFER FEE  {FormatMoney(listing.fee)}";
            statusLabel.text = $"FOCUSED  /  {listing.player.displayName.ToUpperInvariant()}  /  {listing.player.position}";
        }

        private void PurchaseSelected()
        {
            if (selected == null)
            {
                statusLabel.text = "SELECT A PLAYER FIRST";
                return;
            }
            // This screen signs directly through the squad. TransferMarketManager's
            // offer and window checks only apply to the separate offer flow.
            var result = squad != null ? squad.SignPlayer(selected.player, selected.fee, career) : SigningResult.SquadUnavailable;
            if (result != SigningResult.Signed)
            {
                statusLabel.text = SigningError(result);
                return;
            }
            statusLabel.text = $"SIGNED  /  {selected.player.displayName.ToUpperInvariant()}  /  WELCOME TO THE CLUB";
            listings.Remove(selected);
            selected = null;
            detailsTitle.text = "SELECT A PLAYER";
            detailsBody.text = "The player has joined your squad.";
            RenderCards();
        }

        private static List<TransferListing> CreateListingsFromDatabase(FootballWorldDatabase database)
        {
            return database.players.Select(player =>
            {
                Enum.TryParse(player.position, true, out PlayerPosition position);
                return new TransferListing
                {
                    player = new PlayerData
                    {
                        id = player.id,
                        displayName = player.displayName,
                        position = position,
                        overall = player.overall,
                        pace = player.pace,
                        shooting = player.shooting,
                        passing = player.passing,
                        dribbling = player.dribbling,
                        defending = player.defending,
                        physicality = player.physicality
                    },
                    currentClub = database.FindClub(player.clubId)?.displayName ?? "Unknown Club",
                    fee = player.marketValue,
                    isRecommended = player.overall >= 80
                };
            }).ToList();
        }

        private static List<TransferListing> CreateDemoListings() => new()
        {
            new TransferListing { player = DemoPlayer("adeyemi", "Adeyemi", PlayerPosition.LW, 82, 96, 78, 72), currentClub = "Dortmund", fee = 18500000, isRecommended = true },
            new TransferListing { player = DemoPlayer("szoboszlai", "Szoboszlai", PlayerPosition.CM, 83, 78, 81, 88), currentClub = "Leipzig", fee = 22000000, isRecommended = true },
            new TransferListing { player = DemoPlayer("gimenez", "Giménez", PlayerPosition.CB, 80, 74, 32, 68), currentClub = "Atleti", fee = 14500000 },
            new TransferListing { player = DemoPlayer("cunha", "Cunha", PlayerPosition.ST, 81, 84, 83, 76), currentClub = "Wolves", fee = 19500000 },
            new TransferListing { player = DemoPlayer("raya2", "Raya", PlayerPosition.GK, 84, 58, 22, 83), currentClub = "London FC", fee = 12500000 },
            new TransferListing { player = DemoPlayer("frimpong", "Frimpong", PlayerPosition.RB, 85, 96, 62, 79), currentClub = "Leverkusen", fee = 26000000 }
        };

        private static PlayerData DemoPlayer(string id, string name, PlayerPosition position, int overall, int pace, int shooting, int passing) => new() { id = id, displayName = name, position = position, overall = overall, pace = pace, shooting = shooting, passing = passing, dribbling = (pace + passing) / 2, defending = position is PlayerPosition.CB or PlayerPosition.CDM ? 84 : 48, physicality = 76 };
    }
}
