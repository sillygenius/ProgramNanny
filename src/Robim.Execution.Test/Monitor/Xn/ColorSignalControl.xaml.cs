using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using UserControl = System.Windows.Controls.UserControl;
using Color = System.Windows.Media.Color;
namespace Robim.Execution.Control
{
    public partial class ColorSignalControl : UserControl
    {
        public static readonly DependencyProperty LightColorProperty = DependencyProperty.Register(
            "LightColor", typeof(Color), typeof(ColorSignalControl), new PropertyMetadata(Colors.Red));

        public static readonly DependencyProperty DisplayTextProperty = DependencyProperty.Register(
            "DisplayText", typeof(string), typeof(ColorSignalControl), new PropertyMetadata(""));

        public static readonly DependencyProperty LastUpdatedTimeProperty = DependencyProperty.Register(
            "LastUpdatedTime", typeof(string), typeof(ColorSignalControl), new PropertyMetadata(DateTime.Now.ToString()));

        public event EventHandler ColorChanged;

        public Color LightColor
        {
            get { return (Color)GetValue(LightColorProperty); }
            set { SetValue(LightColorProperty, value); }
        }

        public string DisplayText
        {
            get { return (string)GetValue(DisplayTextProperty); }
            set { SetValue(DisplayTextProperty, value); }
        }

        public string LastUpdatedTime
        {
            get { return (string)GetValue(LastUpdatedTimeProperty); }
            set { SetValue(LastUpdatedTimeProperty, value); }
        }

        public ColorSignalControl()
        {
            InitializeComponent();
            this.LayoutUpdated += ColorSignalControl_LayoutUpdated;
        }

        private void ColorSignalControl_LayoutUpdated(object sender, EventArgs e)
        {
            LastUpdatedTime = DateTime.Now.ToString("t");
            ColorChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}