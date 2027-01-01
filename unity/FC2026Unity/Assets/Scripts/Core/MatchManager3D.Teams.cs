using System.Linq;
using FC2026.Gameplay;
using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class MatchManager3D
    {
        private void ResolveTeamNames(CareerSaveData career)
        {
            if (nationalMatch != null)
            {
                cupTie = true;
                matchLabel = "NATIONS " + (nationalMatch.Round == 1 ? "QF" : nationalMatch.Round == 2 ? "SF" : "FINAL");
                homeClub = nationalMatch.Home;
                awayClub = nationalMatch.Away;
                homeTeamName = homeClub.Name;
                awayTeamName = awayClub.Name;
                return;
            }
            if (career == null)
                return;

            nextFixture = CareerLeagueSystem.GetNextFixture(career);
            cupTie = nextFixture.Kind == CareerFixtureKind.Cup;
            matchLabel = cupTie ? CareerCupSystem.ShortRoundName(nextFixture.Round) : "LEAGUE";

            homeClub = WorldDatabase.GetClub(career.managedClubId);
            awayClub = WorldDatabase.GetClub(nextFixture.OpponentClubId);
            homeTeamName = homeClub != null ? homeClub.Name : "HOME";
            awayTeamName = awayClub != null ? awayClub.Name : "AWAY";
        }

        private void CreateTeams()
        {
            var homePrimary = homeClub != null ? ToColor(homeClub.PrimaryColor) : new Color(0.96f, 0.96f, 0.99f);
            var homeSecondary = homeClub != null ? ToColor(homeClub.SecondaryColor) : new Color(0.08f, 0.1f, 0.18f);
            var awayPrimary = awayClub != null ? ToColor(awayClub.PrimaryColor) : new Color(0.07f, 0.28f, 0.72f);
            var awaySecondary = awayClub != null ? ToColor(awayClub.SecondaryColor) : new Color(0.03f, 0.08f, 0.2f);
            if (homeClub != null && careerSave != null && homeClub.Id == careerSave.managedClubId)
            {
                var activeKitSlot = CareerKitSystem.GetActiveMatchSlot(homeClub.Id);
                homePrimary = CareerKitSystem.GetPrimary(homeClub.Id, activeKitSlot, homePrimary);
                homeSecondary = CareerKitSystem.GetSecondary(homeClub.Id, activeKitSlot, homeSecondary);
            }
            // Resolve clashes against the selected kit before passing the final shirt colours to the crowd.
            if (ColorDistance(awayPrimary, homePrimary) < 0.4f)
            {
                var original = awayPrimary;
                awayPrimary = ColorDistance(awaySecondary, homePrimary) >= 0.4f
                    ? awaySecondary
                    : homePrimary.grayscale > 0.5f
                        ? new Color(0.07f, 0.12f, 0.26f)
                        : new Color(0.96f, 0.96f, 0.99f);
                awaySecondary = original;
            }

            if (crowdMaterial.HasProperty("_HomeKit"))
            {
                crowdMaterial.SetColor("_HomeKit", homePrimary);
                crowdMaterial.SetColor("_AwayKit", awayPrimary);
            }
            var homeShirt = CreateMaterial(homePrimary, 0.3f);
            var awayShirt = CreateMaterial(awayPrimary, 0.32f);
            var homeKeeperColor = homeClub != null ? ToColor(homeClub.GoalkeeperColor) : new Color(0.95f, 0.65f, 0.08f);
            if (homeClub != null && careerSave != null && homeClub.Id == careerSave.managedClubId)
                homeKeeperColor = CareerKitSystem.GetPrimary(homeClub.Id, 3, homeKeeperColor);
            homeKeeperColor = KeeperColor(homeKeeperColor, homePrimary, awayPrimary);
            var awayKeeperColor = awayClub != null ? ToColor(awayClub.GoalkeeperColor) : new Color(0.88f, 0.17f, 0.22f);
            awayKeeperColor = KeeperColor(awayKeeperColor, homePrimary, awayPrimary, homeKeeperColor);
            var homeKeeper = CreateMaterial(homeKeeperColor, 0.3f);
            var awayKeeper = CreateMaterial(awayKeeperColor, 0.3f);
            var homeShorts = CreateMaterial(homeSecondary, 0.35f);
            var awayShorts = CreateMaterial(awaySecondary, 0.35f);

            stadiumAssets.AddRange(new[] { homeShirt, awayShirt, homeKeeper, awayKeeper, homeShorts, awayShorts });
            var homeLineup = nationalMatch?.HomeXI ?? CareerLineup.Select(
                CareerTransferSystem.GetSquad(careerSave, homeClub?.Id), formationId, careerSave?.nextStarterId);
            var awayLineup = nationalMatch?.AwayXI ?? CareerLineup.Select(
                CareerTransferSystem.GetSquad(careerSave, awayClub?.Id), formationId);

            var homeNumbers = CareerLineup.MatchNumbers(homeLineup);
            var awayNumbers = CareerLineup.MatchNumbers(awayLineup);
            SpawnLineup(homeLineup, homeNumbers, homeShirt, homeKeeper, homeShorts, home: true);
            SpawnLineup(awayLineup, awayNumbers, awayShirt, awayKeeper, awayShorts, home: false);

            opponentBaseTactic = ResolveOpponentBaseTactic();
            opponentTactic = MatchTacticPreset.Balanced;
            ApplyOpponentTactic(opponentBaseTactic);
        }

        private void SpawnLineup(WorldPlayer[] lineup, int[] numbers, Material shirt, Material keeperShirt,
            Material shorts, bool home)
        {
            var side = home ? "Home" : "Away";
            for (var i = 0; i < homeFormation.Length; i++)
            {
                var player = lineup[i];
                var start = homeFormation[i];
                if (!home)
                    start = new Vector3(-start.x, 0f, -start.z);

                // A player filling in out of position follows the tactical role assigned to this formation slot.
                var role = RoleForIndex(i, formationId);
                var playerName = player != null ? player.Name : $"{side} Player {i + 1}";
                var profile = BuildMatchProfile(player, home ? i : i + 11, playerName, numbers[i]);
                var stamina = home && nationalMatch == null
                    ? CareerFitnessSystem.StaminaPercent(careerSave, player?.Id)
                    : 100;
                var isUser = home && i == 9;
                var created = CreatePlayer(playerName, start, role == PlayerRole.Goalkeeper ? keeperShirt : shirt,
                    shorts, isUser, home ? 1 : -1, role, profile, stamina);
                if (isUser)
                    userPlayer = created.GetComponent<FootballPlayerController>();
            }
        }

        private static PlayerMatchProfile BuildMatchProfile(WorldPlayer player, int index, string playerName, int shirtNumber)
        {
            return new PlayerMatchProfile(
                heightScale: HeightScaleFor(player, index),
                widthScale: WidthScaleFor(player, index),
                shooting: ShootingFor(player),
                passing: PassingFor(player),
                defending: DefendingFor(player),
                pace: SpeedFor(player),
                physical: PhysicalFor(player),
                balance: BalanceFor(player),
                agility: AgilityFor(player),
                dribbling: DribblingFor(player),
                skinTone: player != null ? player.SkinTone : WorldHash.Index(playerName, 3),
                hairColor: player != null ? player.HairColor : WorldHash.Index(playerName, 4),
                faceVariant: player != null ? player.FaceVariant : index,
                leftFooted: player != null && player.LeftFooted,
                shirtNumber: shirtNumber,
                hairStyle: player != null ? player.HairStyle : -1);
        }

        private static PlayerRole RoleForIndex(int index, string formation)
        {
            return CareerLineup.RoleForIndex(index, formation) switch
            {
                PlayerPosition.Goalkeeper => PlayerRole.Goalkeeper,
                PlayerPosition.Defender => PlayerRole.Defender,
                PlayerPosition.Midfielder => PlayerRole.Midfielder,
                _ => PlayerRole.Forward
            };
        }

        private static float Attribute01(int value)
        {
            return Mathf.Clamp01((value - 40f) / 54f);
        }

        private static float SkillRating(int value) => Mathf.Lerp(0.32f, 0.95f, Attribute01(value));

        private static float ShootingFor(WorldPlayer player) => player == null ? 0.6f : SkillRating(player.Shooting);
        private static float PassingFor(WorldPlayer player) => player == null ? 0.6f : SkillRating(player.Passing);
        private static float DefendingFor(WorldPlayer player) => player == null ? 0.6f : SkillRating(player.Defending);
        private static float PhysicalFor(WorldPlayer player) => player == null ? 0.5f : SkillRating(player.Physical);
        private static float BalanceFor(WorldPlayer player) => player == null ? 0.6f : SkillRating(player.Balance);
        private static float AgilityFor(WorldPlayer player) => player == null ? 0.6f : SkillRating(player.Agility);
        private static float DribblingFor(WorldPlayer player) => player == null ? 0.6f : SkillRating(player.Dribbling);

        private static float SpeedFor(WorldPlayer player)
        {
            return player == null ? 0.96f : 0.88f + Attribute01(player.Pace) * 0.26f;
        }

        private static float HeightScaleFor(WorldPlayer player, int index)
        {
            if (player != null)
                return Mathf.Clamp(player.HeightCm / 182f, 0.88f, 1.18f);
            return 0.95f + ((index * 7) % 11) * 0.012f;
        }

        private static float WidthScaleFor(WorldPlayer player, int index)
        {
            if (player != null)
                return Mathf.Clamp(0.9f + Attribute01(player.Physical) * 0.24f, 0.82f, 1.18f);
            return index is 2 or 3 or 9 ? 1.07f : 0.96f;
        }

        private static Color ToColor(WorldColor color)
        {
            return new Color(color.R, color.G, color.B);
        }

        private static Color KeeperColor(Color preferred, params Color[] otherShirts)
        {
            float Separation(Color candidate) => otherShirts.Min(other => ColorDistance(candidate, other));
            if (Separation(preferred) >= 0.4f)
                return preferred;

            var options = new Color[]
            {
                new Color32(255, 196, 20, 255), new Color32(13, 219, 155, 255),
                new Color32(248, 52, 121, 255), new Color32(108, 56, 222, 255),
                new Color32(24, 34, 51, 255), new Color32(245, 249, 255, 255)
            };
            return options.OrderByDescending(Separation).First();
        }

        private static float ColorDistance(Color left, Color right)
        {
            var red = left.r - right.r;
            var green = left.g - right.g;
            var blue = left.b - right.b;
            return Mathf.Sqrt(red * red + green * green + blue * blue);
        }

        private static Color SkinColorFor(int skinTone)
        {
            switch (Mathf.Clamp(skinTone, 0, 4))
            {
                case 0:
                    return new Color(0.86f, 0.68f, 0.55f);
                case 1:
                    return new Color(0.76f, 0.56f, 0.42f);
                case 2:
                    return new Color(0.64f, 0.44f, 0.31f);
                case 3:
                    return new Color(0.45f, 0.29f, 0.20f);
                default:
                    return new Color(0.32f, 0.20f, 0.14f);
            }
        }

        private static Color HairColorFor(int hairColor)
        {
            switch (Mathf.Clamp(hairColor, 0, 3))
            {
                case 0:
                    return new Color(0.035f, 0.025f, 0.02f);
                case 1:
                    return new Color(0.13f, 0.08f, 0.05f);
                case 2:
                    return new Color(0.26f, 0.16f, 0.08f);
                default:
                    return new Color(0.62f, 0.48f, 0.24f);
            }
        }

        private GameObject CreatePlayer(string name, Vector3 start, Material shirt, Material shorts,
            bool user, int attackDirection, PlayerRole role, PlayerMatchProfile profile, int staminaPercent = 100)
        {
            var player = new GameObject(name);
            player.transform.SetParent(transform);
            player.transform.position = start;

            var rigidbody = player.AddComponent<Rigidbody>();
            rigidbody.mass = 78f;
            rigidbody.linearDamping = 4.2f;
            rigidbody.angularDamping = 8f;
            rigidbody.constraints = RigidbodyConstraints.FreezeRotation;
            rigidbody.interpolation = RigidbodyInterpolation.Interpolate;

            var capsule = player.AddComponent<CapsuleCollider>();
            capsule.height = 1.82f * profile.HeightScale;
            capsule.radius = 0.31f * profile.WidthScale;
            capsule.center = new Vector3(0, capsule.height / 2f, 0);

            var torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            torso.name = "3D Body";
            torso.transform.SetParent(player.transform);
            torso.transform.localPosition = new Vector3(0, 0.9f * profile.HeightScale, 0);
            torso.transform.localScale = new Vector3(0.62f * profile.WidthScale, 0.9f * profile.HeightScale, 0.5f * profile.WidthScale);
            torso.GetComponent<Renderer>().material = shirt;
            Destroy(torso.GetComponent<Collider>());

            var lower = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lower.name = "Shorts";
            lower.transform.SetParent(player.transform);
            lower.transform.localPosition = new Vector3(0, 0.78f * profile.HeightScale, 0);
            lower.transform.localScale = new Vector3(0.62f * profile.WidthScale, 0.34f, 0.46f * profile.WidthScale);
            lower.GetComponent<Renderer>().material = shorts;
            Destroy(lower.GetComponent<Collider>());

            var resolvedSkinTone = profile.SkinTone;
            var resolvedHairColor = profile.HairColor;
            var skin = CreateMaterial(SkinColorFor(resolvedSkinTone), 0.38f);
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(player.transform);
            head.transform.localPosition = new Vector3(0, 1.95f * profile.HeightScale, 0.04f);
            head.transform.localScale = Vector3.one * 0.42f;
            head.GetComponent<Renderer>().material = skin;
            Destroy(head.GetComponent<Collider>());

            var hair = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            hair.name = "Hair";
            hair.transform.SetParent(head.transform);
            hair.transform.localPosition = new Vector3(0, 0.34f, -0.02f);
            hair.transform.localScale = new Vector3(1.02f, 0.45f, 1.02f);
            hair.GetComponent<Renderer>().material = CreateMaterial(HairColorFor(resolvedHairColor), 0.52f);
            Destroy(hair.GetComponent<Collider>());

            var controller = player.AddComponent<FootballPlayerController>();
            controller.Configure(role, start, attackDirection, profile, staminaPercent);
            controller.SetUserControlled(user);

            var ai = player.AddComponent<SimpleFootballAI>();
            ai.Configure(start, attackDirection, role, role == PlayerRole.Goalkeeper ? 0.9f : profile.Pace);
            ai.SetDifficultyPreset(controller.TeamId == 1
                ? selectedTeammateDifficulty
                : selectedDifficulty);
            ai.enabled = !user;

            playerStarts.Add((player.transform, start));
            return player;
        }

        private void HandleTacticShortcuts()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1))
                ApplyHomeTactic(MatchTacticPreset.Balanced);
            else if (Input.GetKeyDown(KeyCode.Alpha2))
                ApplyHomeTactic(MatchTacticPreset.HighPress);
            else if (Input.GetKeyDown(KeyCode.Alpha3))
                ApplyHomeTactic(MatchTacticPreset.CounterAttack);
            else if (Input.GetKeyDown(KeyCode.Alpha4))
                ApplyCpuDifficulty(MatchDifficultyPreset.Easy);
            else if (Input.GetKeyDown(KeyCode.Alpha5))
                ApplyCpuDifficulty(MatchDifficultyPreset.Standard);
            else if (Input.GetKeyDown(KeyCode.Alpha6))
                ApplyCpuDifficulty(MatchDifficultyPreset.Hard);
            else if (Input.GetKeyDown(KeyCode.Alpha7))
                ApplyTeammateCpuDifficulty(MatchDifficultyPreset.Easy);
            else if (Input.GetKeyDown(KeyCode.Alpha8))
                ApplyTeammateCpuDifficulty(MatchDifficultyPreset.Standard);
            else if (Input.GetKeyDown(KeyCode.Alpha9))
                ApplyTeammateCpuDifficulty(MatchDifficultyPreset.Hard);
        }

        private static void SetTeamTactic(int teamId, MatchTacticPreset preset)
        {
            foreach (var player in FootballPlayerController.All)
            {
                if (player == null || player.TeamId != teamId)
                    continue;

                var ai = player.GetComponent<SimpleFootballAI>();
                if (ai != null)
                    ai.SetTacticPreset(preset);
            }
        }

        private void ApplyHomeTactic(MatchTacticPreset preset)
        {
            selectedTactic = preset;
            SetTeamTactic(1, preset);
        }

        private void ApplyOpponentTactic(MatchTacticPreset preset)
        {
            var changed = opponentTactic != preset;
            opponentTactic = preset;
            SetTeamTactic(-1, preset);

            if (!changed || !live)
                return;

            commentary = preset switch
            {
                MatchTacticPreset.HighPress => "The visitors push higher to win the ball.",
                MatchTacticPreset.CounterAttack => "The visitors look to break quickly.",
                _ => "The visitors return to a balanced shape."
            };
            nextCommentaryAt = matchElapsed + 14f;
        }

        private void UpdateOpponentTactic()
        {
            var goalDifference = awayScore - homeScore;
            var timeRemaining = RemainingMatchFraction;
            // Start each check from the base tactic so a temporary chase or lead can end as the score changes.
            var tactic = opponentBaseTactic;

            if (goalDifference < 0 && (timeRemaining <= 0.42f || goalDifference <= -2))
                tactic = MatchTacticPreset.HighPress;
            else if (goalDifference > 0 && (timeRemaining <= 0.2f || goalDifference >= 2))
                tactic = MatchTacticPreset.CounterAttack;

            ApplyOpponentTactic(tactic);
        }

        private MatchTacticPreset ResolveOpponentBaseTactic()
        {
            if (awayClub == null)
                return MatchTacticPreset.Balanced;

            var identityHash = 0;
            var identity = !string.IsNullOrEmpty(awayClub.Id)
                ? awayClub.Id
                : awayClub.Name ?? string.Empty;
            for (var i = 0; i < identity.Length; i++)
                identityHash = (identityHash * 31 + identity[i]) % 3;

            var styleIndex = (Mathf.Max(0, awayClub.Strength) + identityHash) % 3;
            return (MatchTacticPreset)styleIndex;
        }

        private void ApplyCpuDifficulty(MatchDifficultyPreset preset)
        {
            selectedDifficulty = preset;
            foreach (var player in FootballPlayerController.All)
            {
                if (player == null || player.TeamId == 1)
                    continue;

                var ai = player.GetComponent<SimpleFootballAI>();
                if (ai != null)
                    ai.SetDifficultyPreset(preset);
            }
        }

        private void ApplyTeammateCpuDifficulty(MatchDifficultyPreset preset)
        {
            selectedTeammateDifficulty = preset;
            foreach (var player in FootballPlayerController.All)
            {
                if (player == null || player.TeamId != 1 || player.IsUserControlled)
                    continue;

                var ai = player.GetComponent<SimpleFootballAI>();
                if (ai != null)
                    ai.SetDifficultyPreset(preset);
            }
        }

        private void FindUserPlayer()
        {
            foreach (var controller in FootballPlayerController.All)
            {
                if (controller == null || !controller.IsUserControlled)
                    continue;
                userPlayer = controller;
                broadcastCamera?.SetControlledPlayer(userPlayer.transform);
                return;
            }
        }

        private void UpdateAutoSwitch()
        {
            if (userPlayer == null || ball == null)
                return;

            autoSwitchTimer = Mathf.Max(0f, autoSwitchTimer - Time.deltaTime);
            if (autoSwitchTimer > 0f)
                return;

            var owner = ball.Owner;
            if (owner == null || owner.TeamDirection == userPlayer.TeamDirection)
                return;

            var ballPosition = FootballPlayerController.SwitchTarget(ball, userPlayer.TeamId);
            var userDistance = FlatDistance(userPlayer.transform.position, ballPosition);
            var best = FootballPlayerController.FindNearestTo(ballPosition, userPlayer.TeamDirection, true);
            if (best == null || best == userPlayer)
                return;

            var bestDistance = FlatDistance(best.transform.position, ballPosition);
            if (bestDistance > userDistance - 5f)
                return;

            // Auto-switch to the player who passed the distance check. Manual cycling
            // can skip that player when the user recently switched away from them.
            SetControlledPlayer(best);
            autoSwitchTimer = 0.9f;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        internal void OnPassReceived(FootballPlayerController receiver, Transform passer,
            FootballPlayerController keeperOutletUser)
        {
            var active = FootballPlayerController.ActiveUserPlayer;
            if (active == null || (active.transform != passer && active != keeperOutletUser) || active.IsFollowingPass ||
                receiver.IsGoalkeeper || receiver.TeamId != active.TeamId || receiver == active)
                return;

            // Manual switches can happen between the last Update and this physics tick.
            userPlayer = active;
            SetControlledPlayer(receiver);
            // Switching clears the receiver's input queue. Copy held charges only after the switch.
            receiver.ContinueInputFrom(active);
            if (active.transform == passer)
                active.GetComponent<SimpleFootballAI>()?.OfferReturnPass(receiver);
        }

        private void SetControlledPlayer(FootballPlayerController selected)
        {
            if (selected == null)
                return;
            if (userPlayer != null && userPlayer != selected)
            {
                userPlayer.SetUserControlled(false);
                var previousAI = userPlayer.GetComponent<SimpleFootballAI>();
                if (previousAI != null)
                    previousAI.enabled = true;
            }

            var selectedAI = selected.GetComponent<SimpleFootballAI>();
            if (selectedAI != null)
                selectedAI.enabled = false;
            selected.SetUserControlled(true);
            if (Application.isMobilePlatform)
                selected.SetMobileMove(touches.Move, touches.Held(MatchControl.Sprint));
            userPlayer = selected;
            broadcastCamera?.SetControlledPlayer(selected.transform);
        }
    }
}
