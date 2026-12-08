using System.Windows;
using System.Windows.Media;
using Control = System.Windows.Controls.Control;

namespace VideoPlayer.App;

public sealed class MaterialIcon : Control
{
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
        nameof(Data), typeof(Geometry), typeof(MaterialIcon), new PropertyMetadata(Geometry.Empty));

    public Geometry Data
    {
        get => (Geometry)GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }
}
