namespace System.Runtime.CompilerServices
{
    // Lets C# records work on .NET Framework.
    internal static class IsExternalInit { }
}

namespace CrosshairDot
{
    internal static class Mth
    {
        public static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
        public static float Clamp(float value, float min, float max) => value < min ? min : value > max ? max : value;
    }
}
