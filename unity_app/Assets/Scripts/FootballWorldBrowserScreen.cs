using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static FC2026.RuntimeUI;

namespace FC2026
{
    public sealed class FootballWorldBrowserScreen : MonoBehaviour
    {
        [SerializeField] private FC2026UITheme theme;
        [SerializeField] private FootballWorldDatabase database;
        [SerializeField] private Canvas canvas;
        [SerializeField] private bool startOnPlayers;

        private Transform grid;
        private TMP_Text modeLabel;
        private TMP_Text titleLabel;
        private TMP_Text detailLabel;
        private TMP_Text statusLabel;
        private readonly List<GameObject> cards = new();
        private bool showPlayers;
        private string search = string.Empty;

        private void Start()
        {
            database ??= FindFirstObjectByType<FootballWorldCatalogLoader>()?.Database;
            showPlayers = startOnPlayers;
            BuildScreen();
        }

        public void BuildScreen()
        {
            theme = LoadTheme(theme);
            if (canvas == null)
                canvas = CreateCanvas("Football World Canvas");
            foreach (Transform child in canvas.transform)
                Destroy(child.gameObject);
            var shell = Panel(canvas.transform, "FootballWorldBrowser", theme.overlay, Vector2.zero, Vector2.one);
            titleLabel = Label(shell.transform, showPlayers ? "PLAYER DATABASE" : "CLUB DATABASE", 38, theme.heading, TextAlignmentOptions.TopLeft);
            Anchor(titleLabel.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(theme.pagePadding, -30), new Vector2(720, 60));
            var subtitle = Label(shell.transform, "FOOTBALL WORLD  /  ORIGINAL V1 CATALOG", 13, theme.muted, TextAlignmentOptions.TopLeft);
            Anchor(subtitle.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(theme.pagePadding, -88), new Vector2(620, 26));

            BuildFilters(shell);
            BuildCatalog(shell);
            BuildDetails(shell);
            RenderCards();
        }

        private void BuildFilters(GameObject shell)
        {
            var rail = Panel(shell.transform, "CatalogRail", theme.panel, new Vector2(0, 1), new Vector2(1, 1));
            Anchor(rail.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(1, 1), new Vector2(theme.pagePadding, -154), new Vector2(-theme.pagePadding, -110));
            modeLabel = Label(rail.transform, $"VIEW  /  {(showPlayers ? "PLAYERS" : "CLUBS")}", 15, theme.focus, TextAlignmentOptions.Left);
            Anchor(modeLabel.rectTransform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(18, 0), new Vector2(220, 0));
            var toggle = CreateButton(theme, rail.transform, showPlayers ? "SHOW CLUBS" : "SHOW PLAYERS", theme.focus, ToggleMode);
            Anchor(toggle.GetComponent<RectTransform>(), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-18, 0), new Vector2(190, 42));
            var searchButton = CreateButton(theme, rail.transform, search.Length == 0 ? "FILTER: ALL" : $"FILTER: {search.ToUpperInvariant()}", theme.focus, CycleSearch);
            Anchor(searchButton.GetComponent<RectTransform>(), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-220, 0), new Vector2(180, 42));
        }

        private void BuildCatalog(GameObject shell)
        {
            var listPanel = Panel(shell.transform, "CatalogList", theme.panelSoft, new Vector2(0, 0), new Vector2(.66f, 1));
            Anchor(listPanel.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(.66f, 1), new Vector2(theme.pagePadding, 86), new Vector2(-12, -176));
            var scroll = listPanel.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            var content = Panel(listPanel.transform, "CatalogGrid", new Color(0, 0, 0, 0), new Vector2(0, 1), new Vector2(1, 1));
            content.GetComponent<RectTransform>().pivot = new Vector2(.5f, 1);
            content.GetComponent<RectTransform>().sizeDelta = new Vector2(0, showPlayers ? 1500 : 620);
            scroll.content = content.GetComponent<RectTransform>();
            ConfigureCardGrid(content, new Vector2(205, showPlayers ? 178 : 152), theme.cardGap);
            grid = content.transform;
        }

        private void BuildDetails(GameObject shell)
        {
            var detailPanel = Panel(shell.transform, "CatalogDetail", theme.panel, new Vector2(.68f, 0), new Vector2(1, 1));
            Anchor(detailPanel.GetComponent<RectTransform>(), new Vector2(.68f, 0), new Vector2(1, 1), new Vector2(8, 86), new Vector2(-theme.pagePadding, -176));
            var eyebrow = Label(detailPanel.transform, "SELECT AN ITEM", 12, theme.focus, TextAlignmentOptions.TopLeft);
            Anchor(eyebrow.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -40), new Vector2(-24, 20));
            detailLabel = Label(detailPanel.transform, showPlayers ? "Choose a player" : "Choose a club", 18, theme.body, TextAlignmentOptions.TopLeft);
            Anchor(detailLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(24, 24), new Vector2(-24, -62));
            statusLabel = Label(shell.transform, $"{database?.clubs.Count ?? 0} CLUBS  •  {database?.players.Count ?? 0} PLAYERS  •  {database?.leagues.Count ?? 0} LEAGUES", 13, theme.muted, TextAlignmentOptions.Left);
            Anchor(statusLabel.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(theme.pagePadding, 24), new Vector2(-theme.pagePadding, 64));
        }

        private void RenderCards()
        {
            foreach (var card in cards)
                Destroy(card);
            cards.Clear();
            if (database == null)
                return;
            if (showPlayers)
            {
                // Only the first 80 player matches get cards. Narrowing the search can
                // reveal a valid player missing from the initial view.
                foreach (var player in database.players.Where(MatchesSearch).Take(80))
                    cards.Add(PlayerCard(player));
            }
            else
            {
                foreach (var club in database.clubs.Where(MatchesSearch))
                    cards.Add(ClubCard(club));
            }
            modeLabel.text = $"VIEW  /  {(showPlayers ? "PLAYERS" : "CLUBS")}";
            titleLabel.text = showPlayers ? "PLAYER DATABASE" : "CLUB DATABASE";
        }

        private GameObject PlayerCard(WorldPlayerDefinition player)
        {
            var card = Panel(grid, player.id, theme.CardTierColor(player.overall), Vector2.zero, Vector2.one);
            card.GetComponent<RectTransform>().sizeDelta = new Vector2(205, 178);
            MakeClickable(card, () => SelectPlayer(player));
            Label(card.transform, player.overall.ToString(), 30, theme.inverse, TextAlignmentOptions.TopLeft).rectTransform.anchoredPosition = new Vector2(14, -12);
            Label(card.transform, player.position, 12, theme.inverse, TextAlignmentOptions.TopRight).rectTransform.anchoredPosition = new Vector2(-12, -16);
            var name = Label(card.transform, player.displayName.ToUpperInvariant(), 15, theme.inverse, TextAlignmentOptions.Center);
            Anchor(name.rectTransform, new Vector2(0, .45f), new Vector2(1, .75f), new Vector2(8, 0), new Vector2(-8, 0));
            var club = database.FindClub(player.clubId);
            var meta = Label(card.transform, $"{club?.shortName ?? player.clubId}  •  €{player.marketValue / 1000000f:0.0}M", 11, theme.inverse, TextAlignmentOptions.Bottom);
            Anchor(meta.rectTransform, Vector2.zero, new Vector2(1, 0), new Vector2(8, 10), new Vector2(-8, 38));
            return card;
        }

        private GameObject ClubCard(WorldClubDefinition club)
        {
            var card = Panel(grid, club.id, theme.panel, Vector2.zero, Vector2.one);
            card.GetComponent<RectTransform>().sizeDelta = new Vector2(205, 152);
            MakeClickable(card, () => SelectClub(club));
            var accent = Panel(card.transform, "Accent", ParseColor(club.primaryColorHex), new Vector2(0, 0), new Vector2(0, 1));
            accent.GetComponent<RectTransform>().sizeDelta = new Vector2(7, 0);
            Label(card.transform, club.shortName, 26, theme.focus, TextAlignmentOptions.TopLeft).rectTransform.anchoredPosition = new Vector2(22, -16);
            var name = Label(card.transform, club.displayName.ToUpperInvariant(), 16, theme.heading, TextAlignmentOptions.Left);
            Anchor(name.rectTransform, new Vector2(0, .45f), new Vector2(1, .8f), new Vector2(22, 0), new Vector2(-12, 0));
            var meta = Label(card.transform, $"{club.country}  •  {club.stadiumName}", 11, theme.muted, TextAlignmentOptions.Bottom);
            Anchor(meta.rectTransform, Vector2.zero, new Vector2(1, 0), new Vector2(22, 12), new Vector2(-12, 38));
            return card;
        }

        private void SelectPlayer(WorldPlayerDefinition player)
        {
            var club = database.FindClub(player.clubId);
            detailLabel.text =
                $"{player.displayName.ToUpperInvariant()}\n\n" +
                $"{player.position}  /  {club?.displayName}\n\n" +
                $"OVERALL     {player.overall}\nPACE        {player.pace}\nSHOOTING    {player.shooting}\nPASSING     {player.passing}\nDRIBBLING   {player.dribbling}\nDEFENDING   {player.defending}\nPHYSICALITY {player.physicality}\n\n" +
                $"AGE  {player.age}     VALUE  €{player.marketValue / 1000000f:0.0}M";
            statusLabel.text = $"FOCUSED  /  PLAYER  /  {player.id}";
        }

        private void SelectClub(WorldClubDefinition club)
        {
            var players = database.PlayersForClub(club.id);
            detailLabel.text =
                $"{club.displayName.ToUpperInvariant()}\n\n" +
                $"{club.country}  /  {club.leagueId}\n\n" +
                $"STADIUM  {club.stadiumName}\nBUDGET   €{club.startingBudget / 1000000f:0.0}M\nSQUAD    {players.Count} PLAYERS\n\n" +
                $"PRIMARY  {club.primaryColorHex}\nSECONDARY  {club.secondaryColorHex}";
            statusLabel.text = $"FOCUSED  /  CLUB  /  {club.id}";
        }

        private bool MatchesSearch(WorldPlayerDefinition player) => string.IsNullOrEmpty(search) || player.displayName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 || player.position.Equals(search, StringComparison.OrdinalIgnoreCase);
        private bool MatchesSearch(WorldClubDefinition club) => string.IsNullOrEmpty(search) || club.displayName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 || club.shortName.Equals(search, StringComparison.OrdinalIgnoreCase);
        private void ToggleMode()
        {
            showPlayers = !showPlayers;
            BuildScreen();
        }
        private void CycleSearch()
        {
            search = search switch { "" => "a", "a" => "e", _ => "" };
            BuildScreen();
        }

        private static Color ParseColor(string value) => ColorUtility.TryParseHtmlString(value, out var color) ? color : Color.white;
    }
}
