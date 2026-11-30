using System.Collections.Generic;

namespace Doggiehood.Core.Ui
{
    /// <summary>#966: names of the bundled fonts (Resources, no network; all
    /// SIL OFL, see THIRD_PARTY_NOTICES.md). A theme names a font by one of
    /// these; the Unity layer loads it with Resources.Load.</summary>
    public static class UiFontResources
    {
        public const string LilitaOne = "LilitaOne-Regular";
        public const string NunitoRegular = "Nunito-Regular";
        public const string NunitoBold = "Nunito-Bold";
        public const string Baloo2ExtraBold = "Baloo2-ExtraBold";

        /// <summary>The always-present fallback face, used when a themed font
        /// cannot be loaded.</summary>
        public const string Fallback = "DejaVuSans";

        public static readonly IReadOnlyList<string> All = new[]
        {
            LilitaOne, NunitoRegular, NunitoBold, Baloo2ExtraBold,
        };
    }
}
