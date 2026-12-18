using System.Linq;

namespace VAP.Editor {
    internal static class SmoothingSpeeds {
        internal static VAPConfiguration.SmoothingSpeed[] Entries =>
            VAPConfiguration.Current.smoothingSpeeds
                .Where(entry => entry != null && !string.IsNullOrEmpty(entry.name) && !string.IsNullOrEmpty(entry.parameter) && entry.speed > 0f)
                .ToArray();

        internal static VAPConfiguration.SmoothingSpeed Find(string name) => Entries.FirstOrDefault(entry => entry.name == name);
    }
}
