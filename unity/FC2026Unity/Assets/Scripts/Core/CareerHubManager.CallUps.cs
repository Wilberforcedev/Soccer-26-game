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
            // Candidates must fit the selected role and be outside the draft. If the list is empty,
            // check the club filter before changing the national pool.
            nationalOptions = nationalPool.Where(p => p.Position == current.Position &&
                (!myClubOnly || p.ClubId == save.managedClubId) &&
                !nationalDraft.Any(starter => starter.Id == p.Id)).ToArray();
            candidateScroll = Vector2.zero;
            nationalNotice = null;
            nationalError = false;
        }

        private void DrawCallUps(NationsLayout view)
        {
            int chosen = DrawNationalList(view, false, nationalDraft, ref starterScroll,
                automaticXI ? "AUTO XI   •   4-3-3" : "YOUR XI   •   4-3-3");
            if (chosen >= 0)
            {
                selectedSlot = chosen;
                UpdateCandidates();
            }

            var player = nationalDraft[selectedSlot];
            string options = $"{PositionLabel(player.Position)}  •  {nationalOptions.Length} OPTIONS";
            if (view.ListHeading(true).width >= 255f)
                options += myClubOnly ? "  •  MY CLUB" : "  •  ALL CLUBS";
            int replace = DrawNationalList(view, true, nationalOptions, ref candidateScroll, options);
            if (replace >= 0)
            {
                var next = CareerTransferSystem.Clone(nationalOptions[replace]);
                next.ShirtNumber = selectedSlot + 1;
                nationalDraft[selectedSlot] = next;
                automaticXI = false;
                UpdateCandidates();
                nationalNotice = $"{next.Name} selected. Save XI to confirm.";
            }

            NationalMessage(view, "Pick a starter, then a replacement.");
            if (FittedButton(view.Action(0), "AUTO XI", buttonStyle))
            {
                nationalDraft = Selection.Lineup(nationalPool);
                automaticXI = true;
                UpdateCandidates();
                nationalNotice = "Auto XI selected. Save XI to confirm.";
            }
            var filter = view.Action(1);
            string label = filter.width < 120f ? (myClubOnly ? "SHOW ALL" : "MY CLUB")
                : (myClubOnly ? "SHOW ALL CLUBS" : "MY CLUB ONLY");
            if (PageTab(filter, label, myClubOnly))
            {
                myClubOnly = !myClubOnly;
                UpdateCandidates();
            }
            if (FittedButton(view.Action(2), "SAVE XI", primaryButtonStyle))
            {
                // An empty ID list lets the game pick a fresh XI at kickoff. Saving today’s automatic
                // picks as IDs would lock them in as a manual selection.
                var ids = automaticXI ? Array.Empty<string>() : nationalDraft.Select(p => p.Id).ToArray();
                if (Cup.SaveStarters(save, ids, CareerSaveSystem.Save))
                {
                    OpenNationsCup();
                    nationalNotice = automaticXI ? "Automatic selection saved." : "Your starting XI is saved for this season.";
                }
                else
                {
                    nationalError = true;
                    nationalNotice = "Save failed. Your XI is still here.";
                }
            }
        }

        private int DrawNationalList(NationsLayout view, bool candidates, WorldPlayer[] list,
            ref Vector2 scroll, string heading)
        {
            var title = view.ListHeading(candidates);
            var viewport = view.ListViewport(candidates);
            float width = view.PlayerWidth;
            FittedLabel(new Rect(title.x + 4f, title.y, width - 40f, title.height), heading, cardTitleStyle);
            FittedLabel(new Rect(title.x + width - 34f, title.y, 32f, title.height), "OVR", noticeStyle);
            if (list.Length == 0)
            {
                FittedLabel(viewport, "No other eligible players", noticeStyle);
                return -1;
            }

            int selected = -1;
            float stride = view.PlayerHeight;
            scroll = GUI.BeginScrollView(viewport, scroll, new Rect(0f, 0f, width, list.Length * stride));
            int start = Mathf.Max(0, Mathf.FloorToInt(scroll.y / stride));
            int end = Mathf.Min(list.Length, Mathf.CeilToInt((scroll.y + viewport.height) / stride));
            for (int i = start; i < end; i++)
            {
                var p = list[i];
                var row = view.PlayerRow(i);
                var cells = new CallUpRow(row);
                bool active = !candidates && i == selectedSlot;
                GUI.Box(row, GUIContent.none, active ? heroCardStyle : cardStyle);
                if (cells.Portrait.width > 0f)
                    DrawPortrait(cells.Portrait, p);
                FittedLabel(cells.Name, p.Name, active ? highlightStyle : tileLabelStyle);
                string team = WorldDatabase.GetClub(p.ClubId)?.ShortName ?? "Free agent";
                string role = candidates ? $"AGE {p.Age}" : $"#{i + 1}  {PositionLabel(p.Position)}";
                FittedLabel(cells.Detail, $"{role}  •  {team}",
                    p.ClubId == save.managedClubId ? highlightStyle : cardCaptionStyle);
                FittedLabel(cells.Rating, p.Overall.ToString(), matchTeamStyle);
                if (GUI.Button(row, GUIContent.none, hitboxStyle))
                    selected = i;
            }
            GUI.EndScrollView();
            return selected;
        }
    }
}
