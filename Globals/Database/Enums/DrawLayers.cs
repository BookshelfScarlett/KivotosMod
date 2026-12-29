using System;

namespace KivotosMod.Globals.Database.Enums
{
    [Flags]
    public enum KivotosDrawLayer
    {
        BeforeTiles = 1 << 0,
        BeforeNPCs = 1 << 1,
        BeforeProjectiles = 1 << 2,
        BeforePlayer = 1 << 3,
        BeforeDusts = 1 << 4,
        AfterDusts = 1 << 5,
        AfterProjectiles = 1 << 6,
        EndCapture = 1 << 7,
        AboveInterface = 1 << 8
    }
}
