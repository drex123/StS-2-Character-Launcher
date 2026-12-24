using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Sts2Launcher
{
    public partial class PublishWindow : Window
    {
        readonly Launcher _l;
        public PublishWindow(Launcher l)
        {
            _l = l; InitializeComponent();
            foreach (var r in l.Set.Repos) Targets.Children.Add(new RadioButton { Content = new TextBlock { Text = r }, Tag = r, GroupName = "target", Foreground = (Brush)FindResource("Text"), Margin = new Thickness(0, 0, 0, 6), IsChecked = r == l.Set.PublishTo });
        }
        string Folder(string title, string start)
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = title, SelectedPath = Directory.Exists(start) ? start : "" }) return d.ShowDialog() == System.Windows.Forms.DialogResult.OK ? d.SelectedPath : null;
        }
        void PickMod(object s, RoutedEventArgs e) => ModBox.Text = Folder("Тека мода", ModBox.Text != "" ? ModBox.Text : _l.Mods) ?? ModBox.Text;
        void PickImage(object s, RoutedEventArgs e) { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Картинки|*.png;*.jpg;*.jpeg" }; if (d.ShowDialog(this) == true) ImageBox.Text = d.FileName; }
        async void PackAndPush(object s, RoutedEventArgs e)
        {
            string mod = ModBox.Text.Trim(), img = ImageBox.Text.Trim(), name = NameBox.Text.Trim(), about = AboutBox.Text.Trim(), known = _l.Set.PublishRepo;
            var repo = Targets.Children.OfType<RadioButton>().Where(r => r.IsChecked == true).Select(r => (string)r.Tag).FirstOrDefault();
            if (repo == null) { State.Text = "Вибери, у який репозиторій викласти."; return; }
            if (MessageBox.Show(this, $"Викласти персонажа в {repo}?\n\nЙого файли зможе завантажити кожен, хто бачить репозиторій.", Title, MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
            _l.Set.PublishTo = repo; _l.Save(); PackPush.IsEnabled = false; State.Text = "Готую й надсилаю. Якщо GitHub попросить увійти, відкриється його вікно.";
            try
            {
                var h = await Task.Run(() => { var dir = Publish.Copy(repo, known); var x = Publish.Add(mod, img, name, about, dir); Publish.Push(dir, $"{x.name} {x.version}"); return x; });
                State.Text = $"Готово: {h.name} {h.version} уже на GitHub. У лаунчері з'явиться за кілька хвилин.";
            }
            catch (Exception x) { Files.Log("publish: " + x); State.Text = x is Oops ? x.Message : "Не вдалося: " + x.Message; }
            finally { PackPush.IsEnabled = true; }
        }
    }
}
