// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using MonitorArranger.Models;
using MonitorArranger.ViewModels;

namespace MonitorArranger.Views;

/// <summary>
/// Interaction logic for MonitorArrangerWindow.xaml.
/// Displays the monitor arrangement as draggable boxes on a canvas.
/// Each monitor box contains its own orientation dropdown.
/// </summary>
public partial class MonitorArrangerWindow : Window
{
    private readonly MonitorArrangerViewModel _viewModel;
    private readonly int _hostMonitorNumber;
    private MonitorBoxViewModel? _selectedBox;
    private Border? _draggedElement;
    private Point _dragStartPoint;
    private double _dragStartLeft;
    private double _dragStartTop;
    private bool _isDragging;
    private bool _suppressOrientationEvents;

    private readonly Dictionary<MonitorBoxViewModel, Border> _boxVisuals = new();

    public MonitorArrangerWindow(MonitorArrangerViewModel viewModel, int hostMonitorNumber)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _hostMonitorNumber = hostMonitorNumber;
        _viewModel.CloseRequested += (_, _) => Close();

        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        RenderMonitorBoxes();
        StatusTextBlock.Text = _viewModel.StatusText;
    }

    /// <summary>
    /// Renders all monitor boxes on the canvas.
    /// </summary>
    public void RenderMonitorBoxes()
    {
        ArrangementCanvas.Children.Clear();
        _boxVisuals.Clear();

        foreach (var box in _viewModel.MonitorBoxes)
        {
            var border = CreateMonitorBoxVisual(box);
            _boxVisuals[box] = border;

            Canvas.SetLeft(border, box.CanvasLeft);
            Canvas.SetTop(border, box.CanvasTop);

            ArrangementCanvas.Children.Add(border);
        }

        StatusTextBlock.Text = _viewModel.StatusText;
    }

    /// <summary>
    /// Creates the visual element for a single monitor box,
    /// including an embedded orientation dropdown.
    /// </summary>
    private Border CreateMonitorBoxVisual(MonitorBoxViewModel box)
    {
        bool isThisMonitor = box.MonitorNumber == _hostMonitorNumber;

        var border = new Border
        {
            Width = box.BoxWidth,
            Height = box.BoxHeight,
            Background = isThisMonitor
                ? new SolidColorBrush(Color.FromRgb(26, 58, 92))
                : new SolidColorBrush(Color.FromRgb(45, 45, 48)),
            BorderBrush = isThisMonitor
                ? new SolidColorBrush(Color.FromRgb(0, 120, 215))
                : new SolidColorBrush(Color.FromRgb(85, 85, 85)),
            BorderThickness = isThisMonitor ? new Thickness(3) : new Thickness(1.5),
            CornerRadius = new CornerRadius(6),
            Cursor = Cursors.Hand,
            Tag = box,
        };

        var grid = new Grid();

        // Monitor number (large, centered, shifted up to make room for dropdown)
        var numberText = new TextBlock
        {
            Text = box.MonitorNumber.ToString(),
            FontSize = Math.Max(14, box.BoxHeight / 4),
            FontWeight = FontWeights.Bold,
            Foreground = isThisMonitor
                ? new SolidColorBrush(Color.FromRgb(0, 120, 215))
                : new SolidColorBrush(Colors.White),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, Math.Max(4, box.BoxHeight * 0.12), 0, 0),
            Opacity = 0.9,
        };

        // Friendly name (small, below number)
        var nameText = new TextBlock
        {
            Text = TruncateName(box.FriendlyName, (int)(box.BoxWidth / 7)),
            FontSize = 9,
            Foreground = new SolidColorBrush(Color.FromRgb(150, 150, 150)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(4, Math.Max(20, box.BoxHeight * 0.45), 4, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

        // Resolution text (small, top-right)
        var resText = new TextBlock
        {
            Text = $"{box.OriginalWidth}×{box.OriginalHeight}",
            FontSize = 8,
            Foreground = new SolidColorBrush(Color.FromRgb(120, 120, 120)),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 4, 6, 0),
        };

        // "This monitor" indicator
        if (isThisMonitor)
        {
            var indicator = new TextBlock
            {
                Text = "● This monitor",
                FontSize = 8,
                Foreground = new SolidColorBrush(Color.FromRgb(0, 120, 215)),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(6, 4, 0, 0),
            };

            grid.Children.Add(indicator);
        }

        grid.Children.Add(numberText);
        grid.Children.Add(nameText);
        grid.Children.Add(resText);

        // Orientation dropdown embedded at the bottom of the box
        if (box.BoxWidth >= 80 && box.BoxHeight >= 60)
        {
            var combo = CreateOrientationComboBox(box);
            grid.Children.Add(combo);
        }

        border.Child = grid;

        border.MouseLeftButtonDown += MonitorBox_MouseLeftButtonDown;

        bool highlight = isThisMonitor;
        border.MouseEnter += (s, e) =>
        {
            if (!_isDragging)
            {
                border.Background = highlight
                    ? new SolidColorBrush(Color.FromRgb(30, 70, 110))
                    : new SolidColorBrush(Color.FromRgb(55, 55, 60));
            }
        };

        border.MouseLeave += (s, e) =>
        {
            if (!_isDragging)
            {
                border.Background = highlight
                    ? new SolidColorBrush(Color.FromRgb(26, 58, 92))
                    : new SolidColorBrush(Color.FromRgb(45, 45, 48));
            }
        };

        return border;
    }

    /// <summary>
    /// Creates a ComboBox for a specific monitor box's orientation.
    /// </summary>
    private ComboBox CreateOrientationComboBox(MonitorBoxViewModel box)
    {
        var combo = new ComboBox
        {
            Width = Math.Min(box.BoxWidth - 16, 120),
            Height = 22,
            FontSize = 9,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(4, 0, 4, 6),
            Tag = box,
            IsHitTestVisible = true,
        };

        var orientations = new (string Label, DisplayOrientation Value)[]
        {
            ("Landscape", DisplayOrientation.Landscape),
            ("Portrait", DisplayOrientation.Portrait),
            ("Landscape ⟲", DisplayOrientation.LandscapeFlipped),
            ("Portrait ⟲", DisplayOrientation.PortraitFlipped),
        };

        int selectedIndex = 0;
        for (int i = 0; i < orientations.Length; i++)
        {
            combo.Items.Add(new ComboBoxItem
            {
                Content = orientations[i].Label,
                Tag = orientations[i].Value,
                FontSize = 9,
            });

            if (orientations[i].Value == box.Orientation)
            {
                selectedIndex = i;
            }
        }

        _suppressOrientationEvents = true;
        combo.SelectedIndex = selectedIndex;
        _suppressOrientationEvents = false;

        combo.SelectionChanged += OnBoxOrientationChanged;

        // Prevent drag from starting when interacting with the combo
        combo.PreviewMouseLeftButtonDown += (s, e) => e.Handled = true;

        return combo;
    }

    /// <summary>
    /// Handles orientation change from any per-box ComboBox.
    /// </summary>
    private void OnBoxOrientationChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressOrientationEvents)
        {
            return;
        }

        if (sender is ComboBox combo &&
            combo.Tag is MonitorBoxViewModel box &&
            combo.SelectedItem is ComboBoxItem item &&
            item.Tag is DisplayOrientation newOrientation &&
            newOrientation != box.Orientation)
        {
            string? error = _viewModel.OnOrientationChanged(box, newOrientation);

            if (error != null)
            {
                // Revert on failure
                _suppressOrientationEvents = true;
                try
                {
                    for (int i = 0; i < combo.Items.Count; i++)
                    {
                        if (combo.Items[i] is ComboBoxItem ci &&
                            ci.Tag is DisplayOrientation o &&
                            o == box.Orientation)
                        {
                            combo.SelectedIndex = i;
                            break;
                        }
                    }
                }
                finally
                {
                    _suppressOrientationEvents = false;
                }
            }

            RenderMonitorBoxes();
            App.NotifyAllWindowsRefresh();
        }
    }

    private static string TruncateName(string name, int maxLength)
    {
        if (maxLength < 5)
        {
            maxLength = 5;
        }

        return name.Length <= maxLength ? name : name[..(maxLength - 3)] + "...";
    }

    // --- Drag and Drop ---

    private void MonitorBox_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is Border border && border.Tag is MonitorBoxViewModel box)
        {
            SelectMonitorBox(box);
        }
    }

    private void Canvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement element)
        {
            var border = FindParentBorder(element);
            if (border != null && border.Tag is MonitorBoxViewModel box)
            {
                _draggedElement = border;
                _selectedBox = box;
                _dragStartPoint = e.GetPosition(ArrangementCanvas);
                _dragStartLeft = Canvas.GetLeft(border);
                _dragStartTop = Canvas.GetTop(border);
                _isDragging = true;
                ArrangementCanvas.CaptureMouse();

                SelectMonitorBox(box);

                e.Handled = true;
            }
        }
    }

    private void Canvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging || _draggedElement == null || _selectedBox == null)
        {
            return;
        }

        Point currentPoint = e.GetPosition(ArrangementCanvas);
        double deltaX = currentPoint.X - _dragStartPoint.X;
        double deltaY = currentPoint.Y - _dragStartPoint.Y;

        double newLeft = _dragStartLeft + deltaX;
        double newTop = _dragStartTop + deltaY;

        // No clamping — RefitCanvas will re-center everything after drop.
        Canvas.SetLeft(_draggedElement, newLeft);
        Canvas.SetTop(_draggedElement, newTop);

        _selectedBox.CanvasLeft = newLeft;
        _selectedBox.CanvasTop = newTop;
    }

    private void Canvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDragging && _selectedBox != null)
        {
            _isDragging = false;
            ArrangementCanvas.ReleaseMouseCapture();

            _viewModel.OnBoxMoved(_selectedBox, _dragStartLeft, _dragStartTop);

            // RefitCanvas updated all positions/sizes — re-render.
            RenderMonitorBoxes();
            App.NotifyAllWindowsRefresh();
        }

        _draggedElement = null;
    }

    private void SelectMonitorBox(MonitorBoxViewModel box)
    {
        _selectedBox = box;

        foreach (var kvp in _boxVisuals)
        {
            bool isSelected = kvp.Key == box;
            bool isHost = kvp.Key.MonitorNumber == _hostMonitorNumber;
            kvp.Value.BorderBrush = isSelected || isHost
                ? new SolidColorBrush(Color.FromRgb(0, 120, 215))
                : new SolidColorBrush(Color.FromRgb(85, 85, 85));

            if (isSelected && !isHost)
            {
                kvp.Value.BorderThickness = new Thickness(2);
                kvp.Value.BorderBrush = new SolidColorBrush(Color.FromRgb(0, 180, 255));
            }
            else if (!isHost)
            {
                kvp.Value.BorderThickness = new Thickness(1.5);
            }
        }
    }

    private static Border? FindParentBorder(DependencyObject? element)
    {
        while (element != null)
        {
            if (element is Border border && border.Tag is MonitorBoxViewModel)
            {
                return border;
            }

            element = VisualTreeHelper.GetParent(element);
        }

        return null;
    }

    // --- Button Event Handlers ---

    private void OpenDisplaySettings_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.OpenDisplaySettingsCommand.Execute(null);
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ApplyCommand.Execute(null);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.CancelCommand.Execute(null);
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            _viewModel.CancelCommand.Execute(null);
        }
    }
}
