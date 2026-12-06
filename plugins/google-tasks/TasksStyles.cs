using System.Windows;
using System.Windows.Markup;

namespace GlassLedge.Plugins.GoogleTasks;

/// <summary>
/// The look of the widget's controls, as XAML in a string parsed when the widget is built — the same
/// approach as plugins/search-box/SearchBoxStyles.cs, for the same reason: compiled <c>.xaml</c> resources
/// don't resolve across the plugin's own assembly load context (see docs/plugins/theming.md).
/// <para>
/// Every colour is a <c>DynamicResource</c> on one of the <c>PluginTheme</c> names, spelled out because XAML
/// can't read C# constants. That keeps the widget matching its glass in light, dark, High Contrast and
/// whatever colour the person picks.
/// </para>
/// </summary>
internal static class TasksStyles
{
    internal const string TextBoxKey = "TasksTextBoxStyle";
    internal const string NotesBoxKey = "TasksNotesBoxStyle";
    internal const string ButtonKey = "TasksButtonStyle";
    internal const string FlatButtonKey = "TasksFlatButtonStyle";
    internal const string CheckBoxKey = "TasksCheckBoxStyle";

    private const string Xaml = """
        <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">

            <!-- One-line input: a soft tile with an accent ring while focused (as in the Search box). -->
            <Style x:Key="TasksTextBoxStyle" TargetType="TextBox">
                <Setter Property="FontSize" Value="13" />
                <Setter Property="MinHeight" Value="32" />
                <Setter Property="Foreground" Value="{DynamicResource WidgetTextBrush}" />
                <Setter Property="CaretBrush" Value="{DynamicResource WidgetTextBrush}" />
                <Setter Property="Template">
                    <Setter.Value>
                        <ControlTemplate TargetType="TextBox">
                            <Border x:Name="Box" Background="{DynamicResource WidgetTileBrush}" BorderBrush="Transparent"
                                    BorderThickness="2" CornerRadius="10" Padding="8,4">
                                <ScrollViewer x:Name="PART_ContentHost" VerticalAlignment="Center" />
                            </Border>
                            <ControlTemplate.Triggers>
                                <Trigger Property="IsKeyboardFocusWithin" Value="True">
                                    <Setter TargetName="Box" Property="BorderBrush" Value="{DynamicResource WidgetAccentBrush}" />
                                </Trigger>
                            </ControlTemplate.Triggers>
                        </ControlTemplate>
                    </Setter.Value>
                </Setter>
            </Style>

            <!-- Multi-line notes: the same tile, text from the top, wrapping, Enter makes a new line. -->
            <Style x:Key="TasksNotesBoxStyle" TargetType="TextBox" BasedOn="{StaticResource TasksTextBoxStyle}">
                <Setter Property="AcceptsReturn" Value="True" />
                <Setter Property="TextWrapping" Value="Wrap" />
                <Setter Property="VerticalScrollBarVisibility" Value="Auto" />
                <Setter Property="Template">
                    <Setter.Value>
                        <ControlTemplate TargetType="TextBox">
                            <Border x:Name="Box" Background="{DynamicResource WidgetTileBrush}" BorderBrush="Transparent"
                                    BorderThickness="2" CornerRadius="10" Padding="8,6">
                                <ScrollViewer x:Name="PART_ContentHost" VerticalAlignment="Stretch" />
                            </Border>
                            <ControlTemplate.Triggers>
                                <Trigger Property="IsKeyboardFocusWithin" Value="True">
                                    <Setter TargetName="Box" Property="BorderBrush" Value="{DynamicResource WidgetAccentBrush}" />
                                </Trigger>
                            </ControlTemplate.Triggers>
                        </ControlTemplate>
                    </Setter.Value>
                </Setter>
            </Style>

            <!-- A tile button with hover colour and a keyboard focus ring. -->
            <Style x:Key="TasksButtonStyle" TargetType="Button">
                <Setter Property="FontSize" Value="13" />
                <Setter Property="FontWeight" Value="SemiBold" />
                <Setter Property="MinHeight" Value="32" />
                <Setter Property="Foreground" Value="{DynamicResource WidgetTextBrush}" />
                <Setter Property="FocusVisualStyle" Value="{x:Null}" />
                <Setter Property="Cursor" Value="Hand" />
                <Setter Property="Template">
                    <Setter.Value>
                        <ControlTemplate TargetType="Button">
                            <Border x:Name="Face" Background="{DynamicResource WidgetTileBrush}" BorderBrush="Transparent"
                                    BorderThickness="2" CornerRadius="10" Padding="12,0">
                                <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center" />
                            </Border>
                            <ControlTemplate.Triggers>
                                <Trigger Property="IsMouseOver" Value="True">
                                    <Setter TargetName="Face" Property="Background" Value="{DynamicResource WidgetTileHoverBrush}" />
                                </Trigger>
                                <Trigger Property="IsKeyboardFocused" Value="True">
                                    <Setter TargetName="Face" Property="BorderBrush" Value="{DynamicResource WidgetAccentBrush}" />
                                </Trigger>
                                <Trigger Property="IsEnabled" Value="False">
                                    <Setter TargetName="Face" Property="Opacity" Value="0.5" />
                                </Trigger>
                            </ControlTemplate.Triggers>
                        </ControlTemplate>
                    </Setter.Value>
                </Setter>
            </Style>

            <!-- No tile until hovered: for a task's title, the list name and the small header icons. -->
            <Style x:Key="TasksFlatButtonStyle" TargetType="Button">
                <Setter Property="FontSize" Value="13" />
                <Setter Property="Foreground" Value="{DynamicResource WidgetTextBrush}" />
                <Setter Property="FocusVisualStyle" Value="{x:Null}" />
                <Setter Property="Cursor" Value="Hand" />
                <Setter Property="HorizontalContentAlignment" Value="Left" />
                <Setter Property="Template">
                    <Setter.Value>
                        <ControlTemplate TargetType="Button">
                            <Border x:Name="Face" Background="Transparent" BorderBrush="Transparent"
                                    BorderThickness="2" CornerRadius="8" Padding="6,3">
                                <ContentPresenter HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}"
                                                  VerticalAlignment="Center" />
                            </Border>
                            <ControlTemplate.Triggers>
                                <Trigger Property="IsMouseOver" Value="True">
                                    <Setter TargetName="Face" Property="Background" Value="{DynamicResource WidgetTileBrush}" />
                                </Trigger>
                                <Trigger Property="IsKeyboardFocused" Value="True">
                                    <Setter TargetName="Face" Property="BorderBrush" Value="{DynamicResource WidgetAccentBrush}" />
                                </Trigger>
                            </ControlTemplate.Triggers>
                        </ControlTemplate>
                    </Setter.Value>
                </Setter>
            </Style>

            <!-- The round "done" check in front of each task. -->
            <Style x:Key="TasksCheckBoxStyle" TargetType="CheckBox">
                <Setter Property="FocusVisualStyle" Value="{x:Null}" />
                <Setter Property="Cursor" Value="Hand" />
                <Setter Property="VerticalAlignment" Value="Top" />
                <Setter Property="Margin" Value="0,5,4,0" />
                <Setter Property="Template">
                    <Setter.Value>
                        <ControlTemplate TargetType="CheckBox">
                            <Grid Width="20" Height="20">
                                <Ellipse x:Name="Ring" Stroke="{DynamicResource WidgetSecondaryTextBrush}" StrokeThickness="1.6"
                                         Fill="Transparent" />
                                <TextBlock x:Name="Tick" Text="&#x2713;" FontSize="13" FontWeight="Bold" Visibility="Collapsed"
                                           Foreground="{DynamicResource WidgetTextBrush}"
                                           HorizontalAlignment="Center" VerticalAlignment="Center" />
                            </Grid>
                            <ControlTemplate.Triggers>
                                <Trigger Property="IsMouseOver" Value="True">
                                    <Setter TargetName="Ring" Property="Fill" Value="{DynamicResource WidgetTileBrush}" />
                                    <Setter TargetName="Tick" Property="Visibility" Value="Visible" />
                                    <Setter TargetName="Tick" Property="Opacity" Value="0.4" />
                                </Trigger>
                                <Trigger Property="IsChecked" Value="True">
                                    <Setter TargetName="Ring" Property="Fill" Value="{DynamicResource WidgetTileBrush}" />
                                    <Setter TargetName="Ring" Property="Stroke" Value="{DynamicResource WidgetAccentBrush}" />
                                    <Setter TargetName="Tick" Property="Visibility" Value="Visible" />
                                    <Setter TargetName="Tick" Property="Opacity" Value="1" />
                                </Trigger>
                                <Trigger Property="IsKeyboardFocused" Value="True">
                                    <Setter TargetName="Ring" Property="Stroke" Value="{DynamicResource WidgetAccentBrush}" />
                                    <Setter TargetName="Ring" Property="StrokeThickness" Value="2.4" />
                                </Trigger>
                            </ControlTemplate.Triggers>
                        </ControlTemplate>
                    </Setter.Value>
                </Setter>
            </Style>
        </ResourceDictionary>
        """;

    /// <summary>Parses the styles. Called once per widget; the result goes in the body's resources.</summary>
    internal static ResourceDictionary Create() => (ResourceDictionary)XamlReader.Parse(Xaml);
}
