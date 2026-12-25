namespace MouseWithoutBorders.Core;

// The matrix uses Src as a 1-based cell index. Assemble one layout on
// one ordered connection before publishing the names and layout flags.
internal sealed class MatrixAssembler
{
    private string[] names;
    private int used;
    private PackageType type;

    internal string[] Append(DATA packet)
    {
        if (packet.Src == (ID)1)
        {
            names = new string[MachineStuff.MAX_MACHINE];
            type = packet.Type;
            used = 0;
        }

        if (names == null || packet.Type != type || (uint)packet.Src != used + 1)
        {
            names = null;
            return null;
        }

        names[used++] = packet.MachineName;
        if (used != names.Length)
        {
            return null;
        }

        var complete = names;
        names = null;
        return complete;
    }
}
