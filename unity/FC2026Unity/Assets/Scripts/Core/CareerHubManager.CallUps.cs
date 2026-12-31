using System;
using System.Linq;
using FC2026.World;
using UnityEngine;
using Selection = FC2026.Core.CareerNationalSelection;
using Cup = FC2026.Core.CareerNationsCup;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private WorldPlayer[] nationalPool, nationalDraft, nationalOptions;
        private Vector2 starterScroll, candidateScroll;
        private int selectedSlot;
        private bool myClubOnly, automaticXI;

        private void OpenCallUps()
        {
            nationalPage = NationalPage.CallUps;
            nationalPool = Selection.Pool(save, Cup.CountryId(save));
            nationalDraft = Selection.Lineup(nationalPool, save.nations.starters);
            automaticXI = save.nations.starters.Length == 0;
            myClubOnly = false;
            selectedSlot = 0;
            starterScroll = Vector2.zero;
            UpdateCandidates();
        }

        private void UpdateCandidates()
        {
            var current = nationalDraft[selectedSlot];
            nationalOptions = nationalPool.Where(p => p.Position == current.Position &&
                (!myClubOnly || p.ClubId == save.managedClubId) &&
                !nationalDraft.Any(starter => starter.Id == p.Id)).ToArray();
            candidateScroll = Vector2.zero;
            nationalNotice = null;
            nationalError = false;
        }

        private void DrawCallUps(NationsLayout view)
        {
            var player = nationalDraft[selectedSlot];
            int chosen = DrawNationalList(view, false, nationalDraft, ref starterScroll,
                automaticXI ? "AUTO XI   •   4-3-3" : "YOUR XI   •   4-3-3");
            if (chosen >= 0)
            {
                selectedSlot = chosen;
                UpdateCandidates();
                player = nationalDraft[selectedSlot];
            }
            int replace = DrawNationalList(view, true, nationalOptions, ref candidateScroll,
                $"{PositionLabel(player.Position)}   •   {nationalOptions.Length} OPTIONS   •   {(myClubOnly ? "MY CLUB" : "ALL CLUBS")}");
            if (replace >= 0)
            {
                var next = CareerTransferSystem.Clone(nationalOptions[replace]);
                next.ShirtNumber = selectedSlot + 1;
                nationalDraft[selectedSlot] = next;
                automaticXI = false;
                UpdateCandidates();
                nationalNotice = $"{next.Name} replaces {player.Name}. Save XI to confirm.";
            }

            NationalMessage(view, "Choose a starter on the left, then a replacement on the right.");
            if (GUI.Button(view.Action(0, 3), "AUTO XI", nationalButton))
            {
                nationalDraft = Selection.Lineup(nationalPool);
                automaticXI = true;
                UpdateCandidates();
                nationalNotice = "Best available XI selected. Save XI to confirm.";
            }
            if (GUI.Button(view.Action(1, 3), myClubOnly ? "SHOW ALL CLUBS" : "MY CLUB ONLY", nationalButton))
            {
                myClubOnly = !myClubOnly;
                UpdateCandidates();
            }
            if (GUI.Button(view.Action(2, 3), "SAVE XI", nationalPrimary))
            {
                var ids = automaticXI ? Array.Empty<string>() : nationalDraft.Select(p => p.Id).ToArray();
                if (Cup.SaveStarters(save, ids, CareerSaveSystem.Save))
                {
                    OpenNationsCup();
                    nationalNotice = automaticXI ? "Automatic selection saved." : "Your starting XI is saved for this season.";
                }
                else
                {
                    nationalError = true;
                    nationalNotice = "Selection could not be saved. Your changes are still here.";
                }
            }
        }

        private int DrawNationalList(NationsLayout view, bool candidates, WorldPlayer[] list,
            ref Vector2 scroll, string heading)
        {
            var area = view.Players(candidates);
            var title = new Rect(area.x, area.y, area.width, view.HeadingHeight);
            HubLabel(Section(title, 0f, .84f), heading, view.Font, HubTheme.AccentTextColor);
            HubLabel(Section(title, .84f, .16f), "OVR", view.Font, HubTheme.SecondaryTextColor, TextAnchor.MiddleCenter);
            var viewport = new Rect(area.x, title.yMax, area.width, area.height - title.height);
            if (list.Length == 0)
            {
                HubLabel(viewport, "No other eligible players", view.Font, HubTheme.SecondaryTextColor,
                    TextAnchor.MiddleCenter);
                return -1;
            }

            int selected = -1;
            float width = area.width - 20f, stride = view.PlayerHeight;
            scroll = GUI.BeginScrollView(viewport, scroll, new Rect(0f, 0f, width, list.Length * stride));
            int start = Mathf.Max(0, Mathf.FloorToInt(scroll.y / stride));
            int end = Mathf.Min(list.Length, Mathf.CeilToInt((scroll.y + viewport.height) / stride));
            for (int i = start; i < end; i++)
            {
                var p = list[i];
                var row = new Rect(0, i * stride, width, stride - 2f);
                bool active = !candidates && i == selectedSlot;
                GUI.Box(row, GUIContent.none, active ? heroCardStyle : cardStyle);
                float size = Mathf.Min(row.height - 6f, width * .16f);
                DrawPortrait(new Rect(4f, row.center.y - size / 2f, size, size), p);
                float textX = 9f + size;
                var name = new Rect(textX, row.y, width * .84f - textX, row.height * .54f);
                HubLabel(name, p.Name, view.Font, active ? HubTheme.AccentTextColor : HubTheme.TextColor);
                var club = WorldDatabase.GetClub(p.ClubId);
                string team = club?.ShortName ?? "Free agent";
                string role = candidates ? $"AGE {p.Age}" : $"#{i + 1}  {PositionLabel(p.Position)}";
                HubLabel(new Rect(name.x, name.yMax, name.width, row.height * .44f),
                    $"{role}   •   {team}", view.Font - 1,
                    p.ClubId == save.managedClubId ? HubTheme.GoldTextColor : HubTheme.SecondaryTextColor);
                HubLabel(Section(row, .84f, .14f), p.Overall.ToString(), view.Font * 1.12f,
                    HubTheme.TextColor, TextAnchor.MiddleCenter);
                if (GUI.Button(row, GUIContent.none, hitboxStyle))
                    selected = i;
            }
            GUI.EndScrollView();
            return selected;
        }
    }
}
