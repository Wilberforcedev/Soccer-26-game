using System;
using System.Linq;
using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    /// <summary>
    /// Offline career hub for the procedural world. Players browse six
    /// confederations, pick a league format and club, then run a
    /// season. Recent match reports stay with the save while the world
    /// database supplies clubs, base squads and fixtures.
    /// </summary>
    public sealed partial class CareerHubManager : MonoBehaviour
    {
        private static readonly string[] Confederations = { "UEFA", "CONMEBOL", "CONCACAF", "CAF", "AFC", "OFC" };
        private const int InitialBudget = 15_000_000;
        private const float DisabledRowAlpha = 0.4f;

        private CareerSaveData save;
        private GUIStyle hubText;
        private GUIStyle titleStyle;
        private GUIStyle matchTeamStyle;
        private GUIStyle matchVsStyle;
        private GUIStyle headingStyle;
        private GUIStyle bodyStyle;
        private GUIStyle smallStyle;
        private GUIStyle noticeStyle;
        private GUIStyle buttonStyle;
        private GUIStyle primaryButtonStyle;
        private GUIStyle accentButtonStyle;
        private GUIStyle dangerButtonStyle;
        private GUIStyle highlightStyle;
        private GUIStyle rowStyle;
        private GUIStyle selectedRowStyle;
        private GUIStyle panelStyle;
        private GUIStyle cardStyle;
        private GUIStyle heroCardStyle;
        private GUIStyle hitboxStyle;
        private GUIStyle backStyle;
        private GUIStyle iconStyle;
        private GUIStyle cardTitleStyle;
        private GUIStyle cardValueStyle;
        private GUIStyle cardCaptionStyle;
        private GUIStyle dashboardCaptionStyle;
        private GUIStyle tileGlyphStyle;
        private GUIStyle tileLabelStyle;
        private GUIStyle tileCaptionStyle;
        private GUIStyle ovrStyle;
        private GUIStyle statNameStyle;
        private GUIStyle statValueStyle;
        private GUIStyle pitchNameStyle;
        private GUIStyle pitchOvrStyle;
        private GUIStyle pitchPosStyle;
        private GUIStyle subNameStyle;
        private GUIStyle transferOvrStyle;
        private GUIStyle transferNameStyle;
        private GUIStyle pitchStyle;
        private GUIStyle pitchCardStyle;
        private GUIStyle tableHeaderStyle;
        private GUIStyle tableHeaderNameStyle;
        private GUIStyle tableNameStyle;
        private Texture2D tableHeaderTexture;
        private Texture2D tableRowTexture;
        private Texture2D tableAltRowTexture;
        private Texture2D tableHighlightTexture;
        private string notice = "Browse the world and choose a club to begin.";
        private bool showLeagueTable;
        private bool showCupCampaign;
        private bool showHonours;
        private bool showSquadManagement;
        private bool showTransfers;
        private enum TransferTab { Market, Scout, Squad }
        private TransferTab transferTab;
        private string transferNotice;
        private TransferTarget[] visibleTargets;
        private TransferTarget[] marketCache;
        private TransferTarget[] scoutCache;
        private string scoutCacheClubId = string.Empty;
        private string scoutConfederation = "UEFA";
        private string scoutCountryId = string.Empty;
        private string scoutClubId = string.Empty;
        private Vector2 scoutScroll;
        private string selectedTransferPlayerId = string.Empty;
        private TransferReview transferReview;
        private WorldPlayer reviewedPlayer;
        private bool transferSaveFailed;
        private PlayerPosition? transferPosition;
        private bool affordableOnly;
        private bool showHomeScreen = true;
        private bool showSettingsScreen;
        private bool showClubBrowser;
        private bool confirmNewCareer;
        private bool showPlayerDetails;
        private bool showKitRoom;
        private bool showTournamentHub;
        private bool squadListView;
        private WorldPlayer selectedPlayer;
        private int selectedKitSlot;
        private CareerTrainingLoad selectedTrainingLoad = CareerTrainingLoad.Normal;
        private CareerTrainingFocus selectedTrainingFocus = CareerTrainingFocus.Passing;
        private string trainingFocusPlayerId = string.Empty;
        private string trainingNotice = string.Empty;
        private string browserConfederation = "UEFA";
        private enum CareerStart { Single, Division1, Division2 }
        private CareerStart careerStart;
        private bool scoutSecondDivision;
        private bool showOtherDivision;
        private bool showLastSeason;
        private string browserCountryId = string.Empty;
        private string pendingClubId = string.Empty;
        private Vector2 squadScroll;
        private Vector2 transferScroll;
        private Vector2 countryScroll;
        private Vector2 clubScroll;
        private Vector2 leagueTableScroll;
        private Vector2 substitutesScroll;
        private Vector2 honoursScroll;
        private Vector2 playerStatsScroll;
        private Vector2 competitionScroll;
        private int styleScreenWidth = -1;
        private int styleScreenHeight = -1;

        private PlayerPortraitCache portraitCache;

        private void HubLabel(Rect rect, string text, float size, Color32 color,
            TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            if (hubText == null)
            {
                hubText = HubTheme.Label(14, color, anchor, true);
                hubText.padding = new RectOffset();
                hubText.clipping = TextClipping.Ellipsis;
            }
            hubText.fontSize = Mathf.RoundToInt(size);
            hubText.normal.textColor = color;
            hubText.alignment = anchor;
            FittedLabel(rect, text, hubText);
        }

        private void DrawPortrait(Rect bounds, WorldPlayer player)
        {
            portraitCache.Draw(bounds, player.FaceVariant, player.SkinTone);
        }

        private void Awake()
        {
            portraitCache = PlayerPortraitCache.For(gameObject);
            save = CareerSaveSystem.Load();
            if (save != null)
                notice = "Career loaded. Resume or browse for a new club.";
        }

        private void OnGUI()
        {
            if (save != null && MatchIsRunning())
                return;

            InitStyles();
            HubTheme.DrawScreenBackground();
            var panel = HubTheme.CenteredPanel(820f, 680f, 16f);
            GUI.Box(panel, string.Empty, panelStyle);

            DrawCurrentPage(panel);
        }

        private void DrawCurrentPage(Rect panel)
        {
            // A detail page can sit above its parent. Draw just the top page
            // even when a button changes the selection during this GUI event.
            // Several flags can be true during a drill-down. The first matching branch owns input. If
            // Back opens the wrong page, inspect the parent flags left set below it.
            if (nationalDraw != null && save != null)
                DrawNationsCup(panel);
            else if (showReports && save != null)
                DrawMatchReports(panel);
            else if (showFacilities && !showHonours && save != null)
                DrawFacilities(panel);
            else if (academy != null)
                DrawAcademy(panel);
            else if (confirmNewCareer)
                DrawNewCareerConfirmation(panel);
            else if (showLeagueTable)
                DrawLeagueTable(panel);
            else if (showCupCampaign)
                DrawCupCampaign(panel);
            else if (showHonours)
                DrawHonours(panel);
            else if (showSquadManagement)
                DrawSquadManagement(panel);
            else if (showTransfers)
                DrawTransfers(panel);
            else if (showPlayerDetails)
                DrawPlayerDetails(panel);
            else if (showKitRoom)
                DrawKitRoom(panel);
            else if (showTournamentHub)
                DrawTournamentHub(panel);
            else if (showMatchPreview)
                DrawMatchPreview(panel);
            else if (showSettingsScreen)
                DrawSettingsScreen(panel);
            else if (showHomeScreen)
                DrawHomeScreen(panel);
            else if (showClubBrowser || save == null)
                DrawClubBrowser(panel);
            else
                DrawDashboard(panel);
        }

        private void InitStyles()
        {
            // Style font sizes depend on the screen dimensions. A stale size after rotation usually
            // means a cached style missed this reset.
            if (styleScreenWidth != Screen.width || styleScreenHeight != Screen.height)
            {
                styleScreenWidth = Screen.width;
                styleScreenHeight = Screen.height;
                titleStyle = headingStyle = bodyStyle = smallStyle = noticeStyle = null;
                matchTeamStyle = matchVsStyle = null;
                buttonStyle = primaryButtonStyle = accentButtonStyle = dangerButtonStyle = null;
                highlightStyle = rowStyle = selectedRowStyle = panelStyle = null;
                cardStyle = heroCardStyle = hitboxStyle = backStyle = iconStyle = null;
                cardTitleStyle = cardValueStyle = cardCaptionStyle = dashboardCaptionStyle = null;
                tileGlyphStyle = tileLabelStyle = tileCaptionStyle = ovrStyle = null;
                statNameStyle = statValueStyle = pitchNameStyle = null;
                pitchOvrStyle = pitchPosStyle = subNameStyle = pitchStyle = pitchCardStyle = null;
                transferOvrStyle = transferNameStyle = null;
                tableHeaderStyle = tableHeaderNameStyle = tableNameStyle = null;
            }

            titleStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(24f, 24, 40), HubTheme.TextColor, TextAnchor.MiddleLeft, true, true);
            headingStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(30f, 19, 30), HubTheme.TextColor, TextAnchor.MiddleLeft, true, true);
            bodyStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(42f, 14, 22), HubTheme.SecondaryTextColor, TextAnchor.MiddleLeft, false, true);
            smallStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(56f, 11, 17), HubTheme.SecondaryTextColor, TextAnchor.MiddleLeft, false, true);
            noticeStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(58f, 11, 16), HubTheme.SecondaryTextColor, TextAnchor.MiddleCenter, false, true);
            matchTeamStyle ??= HubTheme.Label(
                Mathf.Min(HubTheme.ResponsiveFontSize(34f, 14, 24), Mathf.Clamp(Screen.width / 35, 11, 24)),
                HubTheme.TextColor, TextAnchor.MiddleCenter, true, true);
            matchTeamStyle.clipping = TextClipping.Ellipsis;
            matchVsStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(34f, 18, 30), HubTheme.GoldTextColor, TextAnchor.MiddleCenter, true);
            var buttonFontSize = HubTheme.ResponsiveFontSize(44f, 14, 22);
            buttonStyle ??= HubTheme.SecondaryButton(buttonFontSize);
            primaryButtonStyle ??= HubTheme.PrimaryButton(buttonFontSize);
            accentButtonStyle ??= HubTheme.AccentButton(buttonFontSize);
            dangerButtonStyle ??= HubTheme.DangerButton(buttonFontSize);
            highlightStyle ??= new GUIStyle(smallStyle)
            {
                fontStyle = FontStyle.Bold,
                normal = { textColor = HubTheme.GoldTextColor }
            };
            tableHeaderStyle ??= new GUIStyle(smallStyle)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = HubTheme.TextColor }
            };
            tableNameStyle ??= new GUIStyle(smallStyle)
            {
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(12, 6, 0, 0)
            };
            tableHeaderNameStyle ??= new GUIStyle(tableNameStyle)
            {
                fontStyle = FontStyle.Bold,
                normal = { textColor = HubTheme.TextColor }
            };
            var rowFontSize = HubTheme.ResponsiveFontSize(58f, 11, 18);
            rowStyle ??= HubTheme.Row(rowFontSize, false);
            selectedRowStyle ??= HubTheme.Row(rowFontSize, true);
            panelStyle ??= HubTheme.Panel();
            cardStyle ??= HubTheme.Card();
            heroCardStyle ??= HubTheme.HeroCard();
            hitboxStyle ??= HubTheme.Hitbox();
            backStyle ??= HubTheme.IconButton(HubTheme.ResponsiveFontSize(34f, 17, 26));
            iconStyle ??= HubTheme.IconButton(HubTheme.ResponsiveFontSize(42f, 13, 20));
            cardTitleStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(52f, 12, 18), HubTheme.SecondaryTextColor, TextAnchor.MiddleLeft, true);
            cardValueStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(34f, 18, 28), HubTheme.TextColor, TextAnchor.MiddleLeft, true);
            cardCaptionStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(62f, 10, 15), HubTheme.SecondaryTextColor, TextAnchor.MiddleLeft, false);
            dashboardCaptionStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(94f, 9, 11), HubTheme.SecondaryTextColor, TextAnchor.MiddleLeft, false);
            tileGlyphStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(44f, 14, 22), HubTheme.AccentTextColor, TextAnchor.MiddleCenter, true);
            tileLabelStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(52f, 12, 16), HubTheme.TextColor, TextAnchor.MiddleLeft, true);
            tileCaptionStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(64f, 10, 15), HubTheme.SecondaryTextColor, TextAnchor.MiddleLeft, false);
            ovrStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(44f, 16, 30), HubTheme.TextColor, TextAnchor.MiddleCenter, true);
            statNameStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(56f, 11, 17), HubTheme.SecondaryTextColor, TextAnchor.MiddleLeft, false);
            statValueStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(52f, 12, 19), HubTheme.TextColor, TextAnchor.MiddleRight, true);
            pitchNameStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(82f, 8, 11), HubTheme.TextColor, TextAnchor.MiddleCenter, true);
            pitchNameStyle.clipping = TextClipping.Clip;
            pitchOvrStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(88f, 8, 11), HubTheme.AccentTextColor, TextAnchor.MiddleLeft, true);
            pitchPosStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(92f, 7, 10), HubTheme.SecondaryTextColor, TextAnchor.MiddleRight, true);
            subNameStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(62f, 10, 15), HubTheme.TextColor, TextAnchor.MiddleLeft, true);
            pitchStyle ??= HubTheme.Pitch();
            pitchCardStyle ??= HubTheme.PitchCard();
            transferOvrStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(38f, 20, 30), HubTheme.TextColor, TextAnchor.MiddleLeft, true);
            transferNameStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(62f, 11, 15), HubTheme.TextColor, TextAnchor.MiddleLeft, true);
            transferNameStyle.clipping = TextClipping.Clip;
            tableHeaderTexture ??= HubTheme.SolidTexture(HubTheme.TableHeaderColor);
            tableRowTexture ??= HubTheme.SolidTexture(HubTheme.TableRowColor);
            tableAltRowTexture ??= HubTheme.SolidTexture(HubTheme.TableAltRowColor);
            tableHighlightTexture ??= HubTheme.SolidTexture(HubTheme.HighlightColor);
        }

        private bool DrawMenuTile(Rect rect, string glyph, string label, bool play = false)
        {
            GUI.Box(rect, GUIContent.none, play ? heroCardStyle : cardStyle);
            var pad = Mathf.Clamp(Mathf.Min(rect.height * .16f, rect.width * .055f), 7f, 14f);
            var iconSize = Mathf.Clamp(Mathf.Min(rect.height - pad * 2f, rect.width * .22f), 22f, 52f);
            var iconRect = new Rect(rect.x + pad, rect.y + (rect.height - iconSize) * 0.5f, iconSize, iconSize);
            GUI.Box(iconRect, GUIContent.none, iconStyle);

            if (play)
            {
                var previous = GUI.color;
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(iconRect.x + iconSize * 0.33f, iconRect.y + iconSize * 0.26f,
                    iconSize * 0.38f, iconSize * 0.48f), HubTheme.PlayTexture());
                GUI.color = previous;
            }
            else
            {
                GUI.Label(iconRect, glyph, tileGlyphStyle);
            }

            var textX = iconRect.xMax + pad;
            var textWidth = Mathf.Max(10f, rect.xMax - textX - pad);
            FittedLabel(new Rect(textX, rect.y, textWidth, rect.height), label,
                play ? cardValueStyle : tileLabelStyle);
            return GUI.Button(rect, GUIContent.none, hitboxStyle);
        }

        private bool PageTab(Rect rect, string label, bool selected) =>
            HubTheme.DrawTab(rect, label, selected, buttonStyle, accentButtonStyle);

        private static bool FittedButton(Rect rect, string label, GUIStyle style) =>
            HubTheme.FittedButton(rect, label, style);

        private static void FittedLabel(Rect rect, string label, GUIStyle style) =>
            HubTheme.FittedLabel(rect, label, style);

        private float DrawHeader(Rect panel, string title, string subtitle, bool showBack, Action back,
            float rightReserve = 0f, GUIStyle subtitleStyle = null)
        {
            bool hasSubtitle = !string.IsNullOrEmpty(subtitle);
            var header = new HubHeaderLayout(panel, showBack, hasSubtitle, rightReserve);
            if (showBack && GUI.Button(header.Back, "‹", backStyle))
                back?.Invoke();

            FittedLabel(header.Title, title, headingStyle);
            if (hasSubtitle)
                FittedLabel(header.Subtitle, subtitle, subtitleStyle ?? cardCaptionStyle);

            HubTheme.Divider(header.Divider, HubTheme.PanelEdge);
            return header.BodyTop;
        }

        private static int SquadRating(WorldPlayer[] squad)
        {
            if (squad == null || squad.Length == 0)
                return 0;
            // The rating averages the best eleven overall scores. Formation, fitness and the nominated
            // starter can produce a different eleven on the pitch.
            var selected = squad.Where(player => player != null)
                .OrderByDescending(player => player.Overall)
                .Take(11)
                .ToArray();
            if (selected.Length == 0)
                return 0;
            var total = 0;
            foreach (var player in selected)
                total += player.Overall;
            return Mathf.Clamp(Mathf.RoundToInt(total / (float)selected.Length), 1, 99);
        }

        private static Color32 ToColor32(WorldColor color)
        {
            return new Color32(
                (byte)Mathf.Clamp(color.R * 255f, 0f, 255f),
                (byte)Mathf.Clamp(color.G * 255f, 0f, 255f),
                (byte)Mathf.Clamp(color.B * 255f, 0f, 255f),
                0xFF);
        }

        private void OpenCareerPage(Action openPage, string pageName)
        {
            // Keep the launching menu underneath the shortcut for Back.
            if (save == null)
            {
                showHomeScreen = false;
                showClubBrowser = true;
                notice = "Choose a club before opening " + pageName + ".";
                return;
            }

            openPage();
        }

        private void StartQuickMatch()
        {
            showHomeScreen = false;
            // The hub and match share this GameObject. Disable only the hub so the match can receive
            // input and later return control to the same career.
            enabled = false;
            if (GetComponent<MatchManager3D>() == null)
                gameObject.AddComponent<MatchManager3D>();
        }

        private void Gear(Rect rect, string glyph)
        {
            var size = Mathf.Clamp(rect.height * 0.6f, 22f, 36f);
            GUI.Label(new Rect(rect.xMax - size - 10f, rect.y + (rect.height - size) * 0.5f, size, size),
                glyph, tileGlyphStyle);
        }

        private static Color ToColor(WorldColor color)
        {
            return new Color(color.R, color.G, color.B);
        }

        public void RefreshCareer(bool matchResultSaved = true) =>
            ApplyLoadedCareer(CareerSaveSystem.Load(), matchResultSaved);

        private void ApplyLoadedCareer(CareerSaveData loaded, bool matchResultSaved)
        {
            // A reload can replace every player object. Clear open reviews and selections here before
            // another screen can act on the previous save.
            save = loaded;
            CloseMatchPreview();
            ResetTransferBrowser();
            trainingFocusPlayerId = string.Empty;
            showHomeScreen = true;
            showReports = false;
            CloseNationsCup();
            showFacilities = false;
            squadTraining = null;
            academy = null;
            showSettingsScreen = false;
            showClubBrowser = false;
            showTournamentHub = false;
            showKitRoom = false;
            showPlayerDetails = false;
            selectedPlayer = null;
            showLeagueTable = false;
            showCupCampaign = false;
            showHonours = false;
            showSquadManagement = false;
            showTransfers = false;
            confirmNewCareer = false;
            notice = MatchResultNotice(matchResultSaved);
        }

        private string MatchResultNotice(bool saved)
        {
            if (save == null)
                return "Match ended. Browse the world to start a career.";
            if (!saved)
                return "Match abandoned. No result was recorded.";
            if (save.matchweek == 1 && save.season > 1 && !string.IsNullOrEmpty(save.lastSeasonSummary))
                return save.lastSeasonSummary;

            return "Match saved. Open Match Reports in Career to review it.";
        }

        private bool MatchIsRunning()
        {
            return GetComponent<MatchManager3D>() != null && !enabled;
        }

        private static string PositionLabel(PlayerPosition position)
        {
            switch (position)
            {
                case PlayerPosition.Goalkeeper:
                    return "GK";
                case PlayerPosition.Defender:
                    return "DEF";
                case PlayerPosition.Midfielder:
                    return "MID";
                default:
                    return "FWD";
            }
        }
    }
}
