using MudBlazor;

namespace RangePass.Mobile.Components.Layout;

/// <summary>
/// RangePass colors for MudBlazor: navy and brass.
/// Navy is Primary (app bar, text, links, spinners). Brass is Secondary and is used for the main
/// filled action buttons, always with navy text: brass is too light for text on white.
/// </summary>
public static class RangePassTheme
{
    public static MudTheme Theme { get; } = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#14213D",
            PrimaryContrastText = "#FFFFFF",
            Secondary = "#C9A227",
            SecondaryContrastText = "#14213D",
            Background = "#F3F4F6",
            Surface = "#FFFFFF",
            AppbarBackground = "#14213D",
            AppbarText = "#FFFFFF",
            DrawerBackground = "#FFFFFF",
            DrawerText = "#14213D",
            DrawerIcon = "#14213D",
            TextPrimary = "#14213D",
            TextSecondary = "#4B5563",
            Error = "#B42318",
            LinesDefault = "#D1D5DB",
            Divider = "#D1D5DB"
        },
        LayoutProperties = new LayoutProperties
        {
            DefaultBorderRadius = "6px"
        }
    };
}
