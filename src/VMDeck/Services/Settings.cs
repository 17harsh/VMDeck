using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace VMDeck.Services
{
    internal sealed class SavedVm
    {
        public string Name { get; set; }
        public string SshAlias { get; set; }
        public string Path { get; set; }

        internal static SavedVm Create(string name, string path)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new InvalidDataException("Enter a VM name.");

            var fullPath = Vmrun.Normalize(path);
            if (!File.Exists(fullPath))
                throw new FileNotFoundException("Choose an existing .vmx file.");

            return new SavedVm { Name = name.Trim(), Path = fullPath };
        }
    }

    internal sealed class Settings
    {
        public List<SavedVm> Vms { get; set; }
        public string Selected { get; set; }
        public bool Dark { get; set; }
        public bool ShowLocations { get; set; }
        public bool Compact { get; set; }
        public bool Topmost { get; set; }
        public int? Left { get; set; }
        public int? Top { get; set; }
        public string VmrunPath { get; set; }

        internal static Settings Load(string file, out string warning)
        {
            warning = null;
            try
            {
                var json = File.ReadAllText(file);
                var settings = new JavaScriptSerializer().Deserialize<Settings>(json);
                if (settings == null || settings.Vms == null)
                    throw new InvalidDataException();

                if (settings.Left.HasValue != settings.Top.HasValue ||
                    (settings.VmrunPath != null && (!Path.IsPathRooted(settings.VmrunPath) ||
                    !string.Equals(Path.GetFileName(settings.VmrunPath), "vmrun.exe", StringComparison.OrdinalIgnoreCase))))
                    throw new InvalidDataException();

                var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var aliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var vm in settings.Vms)
                {
                    if (vm == null || string.IsNullOrWhiteSpace(vm.Name))
                        throw new InvalidDataException();

                    if (vm.SshAlias != null && (!GuestSsh.ValidAlias(vm.SshAlias) || !aliases.Add(vm.SshAlias)))
                        throw new InvalidDataException();

                    vm.Path = Vmrun.Normalize(vm.Path);
                    if (!paths.Add(vm.Path))
                        throw new InvalidDataException();
                }

                if (settings.Selected != null && !paths.Contains(settings.Selected))
                    throw new InvalidDataException();

                return settings;
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException ||
                ex is InvalidDataException || ex is IOException || ex is UnauthorizedAccessException || ex is FormatException ||
                ex is OverflowException || ex is NotSupportedException)
            {
                warning = "Settings could not be read. Starting with an empty list.";
            }

            return new Settings { Vms = new List<SavedVm>() };
        }

        internal void Save(string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, new JavaScriptSerializer().Serialize(this));
                if (File.Exists(file))
                    File.Replace(temporary, file, null);
                else
                    File.Move(temporary, file);
            }
            finally
            {
                File.Delete(temporary);
            }
        }
    }
}
