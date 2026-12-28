using System.Reflection;
using System.Windows.Controls;

namespace VMDeck.Views
{
    public partial class HelpContent : UserControl
    {
        public HelpContent()
        {
            InitializeComponent();
            var assembly = typeof(HelpContent).Assembly;
            var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion;
            var build = assembly.GetCustomAttribute<AssemblyFileVersionAttribute>().Version;
            VersionInfo.Text = $"Version {version} · Build {build}";
        }
    }
}
