using System.Windows;
using System.Windows.Input;

using Microsoft.Win32;

using CommunityToolkit.Mvvm.Input;

namespace Bloxstrap.UI.ViewModels.Settings
{
    /// <summary>
    /// Settings KoStrap adds itself: the launch menu's background and the kill sound
    /// </summary>
    public class SonariaViewModel : NotifyPropertyChangedViewModel
    {
        // a GIF is decoded as it plays, but a huge one still makes the menu slow to open
        private const long MaxBackgroundBytes = 25 * 1024 * 1024;

        public ICommand ChooseBackgroundCommand => new RelayCommand(ChooseBackground);

        public ICommand RemoveBackgroundCommand => new RelayCommand(RemoveBackground);

        public bool HasBackground => !String.IsNullOrEmpty(App.Settings.Prop.LaunchMenuBackground);

        public string BackgroundName => HasBackground ? Path.GetFileName(App.Settings.Prop.LaunchMenuBackground) : "";

        public Visibility BackgroundChosenVisibility => HasBackground ? Visibility.Visible : Visibility.Collapsed;

        public ICommand ChooseKillSoundCommand => new RelayCommand(ChooseKillSound);

        public ICommand RemoveKillSoundCommand => new RelayCommand(RemoveKillSound);

        public ICommand TestKillSoundCommand => new RelayCommand(TestKillSound);

        public bool KillSoundEnabled
        {
            get => App.Settings.Prop.KillSoundEnabled;
            set => App.Settings.Prop.KillSoundEnabled = value;
        }

        public double KillSoundVolume
        {
            get => App.Settings.Prop.KillSoundVolume;
            set
            {
                App.Settings.Prop.KillSoundVolume = (int)Math.Round(Math.Clamp(value, 0, 100));
                OnPropertyChanged(nameof(KillSoundVolumeLabel));
            }
        }

        public string KillSoundVolumeLabel => $"{App.Settings.Prop.KillSoundVolume}%";

        public bool HasKillSound => !String.IsNullOrEmpty(App.Settings.Prop.KillSoundPath);

        public string KillSoundName => HasKillSound ? Path.GetFileName(App.Settings.Prop.KillSoundPath) : "No sound chosen";

        public Visibility KillSoundChosenVisibility => HasKillSound ? Visibility.Visible : Visibility.Collapsed;

        private void ChooseKillSound()
        {
            var dialog = new OpenFileDialog
            {
                Filter = Sonaria.KillSound.FileFilter
            };

            if (dialog.ShowDialog() != true)
                return;

            if (!Sonaria.KillSound.IsUsable(dialog.FileName))
            {
                Frontend.ShowMessageBox("That file can't be used as a kill sound. Pick an mp3 or wav file smaller than 5 MB.", MessageBoxImage.Warning);
                return;
            }

            App.Settings.Prop.KillSoundPath = dialog.FileName;
            KillSoundChanged();
        }

        private void RemoveKillSound()
        {
            App.Settings.Prop.KillSoundPath = "";
            KillSoundChanged();
        }

        private void TestKillSound()
        {
            if (!Sonaria.KillSound.IsUsable(App.Settings.Prop.KillSoundPath))
            {
                Frontend.ShowMessageBox("Choose a sound file first (mp3 or wav, up to 5 MB).", MessageBoxImage.Information);
                return;
            }

            Sonaria.KillSound.Play(App.Settings.Prop.KillSoundPath, App.Settings.Prop.KillSoundVolume);
        }

        private void KillSoundChanged()
        {
            OnPropertyChanged(nameof(HasKillSound));
            OnPropertyChanged(nameof(KillSoundName));
            OnPropertyChanged(nameof(KillSoundChosenVisibility));
        }

        private void ChooseBackground()
        {
            var dialog = new OpenFileDialog
            {
                Filter = "Pictures and GIFs|*.gif;*.png;*.jpg;*.jpeg;*.bmp"
            };

            if (dialog.ShowDialog() != true)
                return;

            try
            {
                if (new FileInfo(dialog.FileName).Length > MaxBackgroundBytes)
                {
                    Frontend.ShowMessageBox("That file is bigger than 25 MB, which would make the launch menu slow to open. Pick a smaller picture or GIF.", MessageBoxImage.Warning);
                    return;
                }
            }
            catch (Exception)
            {
                Frontend.ShowMessageBox("That file couldn't be read. Pick another picture or GIF.", MessageBoxImage.Error);
                return;
            }

            App.Settings.Prop.LaunchMenuBackground = dialog.FileName;
            BackgroundChanged();
        }

        private void RemoveBackground()
        {
            App.Settings.Prop.LaunchMenuBackground = "";
            BackgroundChanged();
        }

        private void BackgroundChanged()
        {
            OnPropertyChanged(nameof(HasBackground));
            OnPropertyChanged(nameof(BackgroundName));
            OnPropertyChanged(nameof(BackgroundChosenVisibility));
        }
    }
}
