# Gameplay decision regression checks

Open the active project (`unity/FC2026Unity`) in Unity 6.3 LTS. Open
**Window > General > Test Runner**, select **EditMode**, and run
`FC2026.Tests.FootballAIDecisionTests`.

These tests use isolated GameObjects and reflection to exercise private decision
helpers without starting a full match. Run them with no match scene playing.
They cover held secondary-pressure commands after possession is lost, team
isolation, and shot-angle checks on both sides of the pitch.

## In-game validation still required

- Hold second-man pressure, then cause a loose ball: the nearest teammate should
  pursue it rather than leaving the entire team in defensive shape.
- With an opponent still carrying the ball, the designated teammate should keep
  pressing; other defenders should maintain cover.
- Observe CPU attacks near either corner: prefer crossing/passing/dribbling over
  shooting from a narrow angle. Central close-range chances must remain available.
- Repeat after halftime (reversed attack direction), and on Easy/Standard/Hard.
- Check desktop and Android before tuning the angle threshold further.

The angle threshold is an initial heuristic, not a playtested balance value.
No ball physics or input bindings were changed in this iteration.
