namespace GoldenAxe.Training;

internal static class PolicyAction
{
    public static int Encode(GameInput input) =>
        input.X + 1 | (input.Z + 1) << 2 | (input.Attack ? 16 : 0) |
        (input.Jump ? 32 : 0) | (input.Magic ? 64 : 0) | (input.Run ? 128 : 0) |
        (input.Dismount ? 256 : 0) | (input.AdvanceDialogue ? 512 : 0) | (input.FollowOverPit ? 1024 : 0);

    public static GameInput Decode(int code) => new((code & 3) - 1, ((code >> 2) & 3) - 1,
        (code & 16) != 0, (code & 32) != 0, (code & 64) != 0, (code & 128) != 0,
        (code & 256) != 0, (code & 512) != 0, (code & 1024) != 0);
}
