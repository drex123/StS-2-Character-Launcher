using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;

namespace Sts2Launcher
{
    public partial class PublishWindow : Window
    {
        readonly Launcher _l;
        public PublishWindow(Launcher l) { _l = l; InitializeComponent(); RepoBox.Text = l.Set.PublishRepo; }
        string Folder(string title, string start)
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = title, SelectedPath = Directory.Exists(start) ? start : "" }) return d.ShowDialog() == System.Windows.Forms.DialogResult.OK ? d.SelectedPath : null;
        }
        void PickMod(object s, RoutedEventArgs e) => ModBox.Text = Folder("Тека мода", ModBox.Text != "" ? ModBox.Text : _l.Mods) ?? ModBox.Text;
        void PickRepo(object s, RoutedEventArgs e) => RepoBox.Text = Folder("Тека репозиторію", RepoBox.Text) ?? RepoBox.Text;
        void PickImage(object s, RoutedEventArgs e) { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Картинки|*.png;*.jpg;*.jpeg" }; if (d.ShowDialog(this) == true) ImageBox.Text = d.FileName; }
        async void Pack(object s, RoutedEventArgs e) => await Go(false);
        async void PackAndPush(object s, RoutedEventArgs e) => await Go(true);
        async Task Go(bool push)
        {
            string mod = ModBox.Text.Trim(), img = ImageBox.Text.Trim(), name = NameBox.Text.Trim(), about = AboutBox.Text.Trim(), repo = RepoBox.Text.Trim(), remote = _l.Set.Repo;
            if (push && MessageBox.Show(this, "Викласти персонажа на GitHub? Його файли зможе завантажити кожен, хто бачить репозиторій.", Title, MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
            _l.Set.PublishRepo = repo; _l.Save(); OnlyPack.IsEnabled = PackPush.IsEnabled = false; State.Text = push ? "Готую й надсилаю. Якщо GitHub попросить увійти, відкриється його вікно." : "Готую файли…";
            try
            {
                var h = await Task.Run(() => { var x = Publish.Add(mod, img, name, about, repo); if (push) Publish.Push(repo, $"{x.name} {x.version}", remote); return x; });
                State.Text = push ? $"Готово: {h.name} {h.version} уже на GitHub. У лаунчері з'явиться за кілька хвилин." : $"Файли {h.name} {h.version} підготовлено в теці репозиторію.";
            }
            catch (Exception e) { Files.Log("publish: " + e); State.Text = e is Oops ? e.Message : "Не вдалося: " + e.Message; }
            finally { OnlyPack.IsEnabled = PackPush.IsEnabled = true; }
        }
    }
}
