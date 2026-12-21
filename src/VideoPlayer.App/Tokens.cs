using System.Windows.Media;

namespace VideoPlayer.App;

/// <summary>Colours used from code come from the same tokens as the XAML (App.xaml), never from a literal.</summary>
internal static class Tokens
{
    internal static Brush Brush(string key) => (Brush)System.Windows.Application.Current.FindResource(key);
}
