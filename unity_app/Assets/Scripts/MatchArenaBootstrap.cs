using System.Collections.Generic;
using UnityEngine;
using static FC2026.ArenaBoundary;

namespace FC2026
{
    public sealed class MatchArenaBootstrap : MonoBehaviour
    {
        private const int StrikerSlot = 9;
        private const float PlayerHeight = 1.05f + GroundY;
        private static readonly Vector3[] HomeSlots =
        {
            new(0f, PlayerHeight, -48f),
            new(-25f, PlayerHeight, -29f), new(-8f, PlayerHeight, -31f),
            new(8f, PlayerHeight, -31f), new(25f, PlayerHeight, -29f),
            new(-14f, PlayerHeight, -12f), new(0f, PlayerHeight, -12f), new(14f, PlayerHeight, -12f),
            new(-20f, PlayerHeight, -5f), new(0f, PlayerHeight, -10f), new(20f, PlayerHeight, -5f)
        };

        [SerializeField] private Material pitchMaterial;
        [SerializeField] private Material homeMaterial;
        [SerializeField] private Material awayMaterial;
        [SerializeField] private bool buildOnStart = true;

        private readonly List<Material> generatedMaterials = new();
        private GameObject arena;
        private ArenaPlayController play;
        private MatchManager match;

        public ArenaPlayController Play => play;

        private void Start()
        {
            var game = GameBootstrap.Instance;
            if (buildOnStart && arena == null && game != null && game.Match.State == MatchState.Playing)
                BuildArena();
        }

        [ContextMenu("Build Arena")]
        public void BuildArena()
        {
            ClearArena();
            var game = GameBootstrap.Instance;
            if (game == null)
                return;

            match = game.Match;
            arena = new GameObject("Matchday");
            var grass = ArenaMaterial(pitchMaterial, new Color(.04f, .32f, .12f));
            var pitch = Primitive(PrimitiveType.Cube, "Pitch", grass);
            // Leave a little grass beyond each painted line for the ball to roll on.
            pitch.transform.localScale = new Vector3(HalfWidth * 2f + 4f, GroundY * 2f, HalfLength * 2f + 4f);
            arena.AddComponent<AEROPitchPresentation>().BuildPresentation();

            var ballObject = Primitive(PrimitiveType.Sphere, "Match Ball", ArenaMaterial(null, Color.white));
            ballObject.transform.localScale = Vector3.one * (2f * BallRadius);
            var ball = ballObject.AddComponent<BallController>();

            var homeKit = ArenaMaterial(homeMaterial, game.UserTeam.primaryColor);
            var awayColor = game.OpponentTeam.primaryColor;
            if (KitsClash(homeKit.color, awayColor))
                awayColor = homeKit.color.grayscale < .6f ? Color.white : new Color(.08f, .12f, .2f);
            var awayKit = ArenaMaterial(awayMaterial, awayColor);
            var home = CreateTeam(game.Squad.StartingEleven, ball, true, homeKit);
            var away = CreateTeam(game.OpponentTeam.players, ball, false, awayKit);
            var camera = CreateCamera(ball);
            play = arena.AddComponent<ArenaPlayController>();
            play.Initialize(match, ball, home, away, camera);
            play.BallExited += OnBallExited;
            match.StateChanged += HandleState;
            ResetForKickoff();
        }

        private void HandleState(MatchState state)
        {
            if (state == MatchState.HalfTime)
                ResetForKickoff();
            else if (state == MatchState.Menu)
                ClearArena();
        }

        private FootballerController[] CreateTeam(IReadOnlyList<PlayerData> lineup,
            BallController ball, bool home, Material kit)
        {
            var players = new FootballerController[Mathf.Min(HomeSlots.Length, lineup.Count)];
            for (int slot = 0; slot < players.Length; slot++)
            {
                var player = lineup[slot];
                if (player == null)
                    continue;

                var position = HomeSlots[slot];
                if (!home)
                    position.z = -position.z;

                var obj = Primitive(PrimitiveType.Capsule, $"{player.displayName} ({player.position})", kit);
                obj.transform.position = position;
                obj.transform.localScale = new Vector3(.8f, 1.05f, .8f);
                // The motor supplies the capsule. The primitive's extra collider
                // would obstruct a pass when the player turns.
                var collider = obj.GetComponent<CapsuleCollider>();
                collider.enabled = false;
                Destroy(collider);
                var controller = obj.AddComponent<FootballerController>();
                controller.Initialize(player);
                obj.AddComponent<TacticalAI>().Initialize(ball, position);
                players[slot] = controller;
            }
            return players;
        }

        private void ResetForKickoff()
        {
            ResetTeam(play.Home, true);
            ResetTeam(play.Away, false);
            var taker = play.Home.Length > StrikerSlot ? play.Home[StrikerSlot] : null;
            if (taker == null)
                taker = ArenaTargets.ClosestOutfielder(play.Home, Vector3.zero);
            if (taker != null)
                taker.ResetAt(new Vector3(0f, PlayerHeight, -1f), Vector3.forward);
            play.Kickoff(taker);
        }

        private static void ResetTeam(FootballerController[] team, bool home)
        {
            for (int i = 0; i < team.Length; i++)
            {
                if (team[i] == null)
                    continue;
                var position = HomeSlots[i];
                if (!home)
                    position.z = -position.z;
                team[i].ResetAt(position, home ? Vector3.forward : Vector3.back);
            }
        }

        private MatchCameraController CreateCamera(BallController ball)
        {
            var camera = new GameObject("Match Camera").AddComponent<Camera>();
            camera.transform.SetParent(arena.transform, false);
            camera.transform.position = new Vector3(0f, 22f, -25f);
            camera.transform.LookAt(Vector3.zero);
            camera.fieldOfView = 54f;
            camera.depth = 1f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.02f, .045f, .07f);
            var controller = camera.gameObject.AddComponent<MatchCameraController>();
            controller.Configure(camera, ball);
            return controller;
        }

        private GameObject Primitive(PrimitiveType shape, string label, Material material)
        {
            var item = GameObject.CreatePrimitive(shape);
            item.name = label;
            item.transform.SetParent(arena.transform, false);
            item.GetComponent<Renderer>().sharedMaterial = material;
            return item;
        }

        private static bool KitsClash(Color home, Color away)
        {
            var difference = new Vector3(home.r - away.r, home.g - away.g, home.b - away.b);
            return difference.sqrMagnitude < .3f * .3f;
        }

        private Material ArenaMaterial(Material assigned, Color color)
        {
            // Only materials created below belong to this arena. Putting an assigned
            // material in generatedMaterials would destroy it on the way back to the hub.
            if (assigned != null)
                return assigned;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { color = color };
            generatedMaterials.Add(material);
            return material;
        }

        private void OnDestroy() => ClearArena();

        public void ClearArena()
        {
            if (match != null)
                match.StateChanged -= HandleState;
            if (play != null)
                play.BallExited -= OnBallExited;
            if (arena != null)
            {
                arena.SetActive(false);
                Destroy(arena);
            }
            foreach (var material in generatedMaterials)
                Destroy(material);
            generatedMaterials.Clear();
            arena = null;
            play = null;
        }

        private void OnBallExited(ArenaExit result)
        {
            if (result == ArenaExit.HomeGoal || result == ArenaExit.AwayGoal)
                match.RegisterGoal(result == ArenaExit.HomeGoal);
            // Every exit restarts at the centre, including a shot that went wide.
            // Only the goal cases above change the scoreboard.
            ResetForKickoff();
        }
    }
}
