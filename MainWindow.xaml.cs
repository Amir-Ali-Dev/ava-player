using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;
using Windows.Graphics.Imaging;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.Storage.Pickers;
using Windows.UI;

namespace Ava;

public sealed record Track(StorageFile File, string Title, string Detail);

public sealed partial class MainWindow : Window
{
    private static readonly string[] Formats = [".mp3", ".flac", ".wav", ".m4a", ".aac", ".wma"];
    private readonly MediaPlayer player = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private MediaPlaybackList playlist = new();
    private List<Track> tracks = new();
    private Track? current;
    private bool updating;
    private bool compact;
    private bool loading;
    private SizeInt32 regularSize;

    public MainWindow()
    {
        InitializeComponent();
        Title = "Ava • آوا";
        Seek.ValueChanged += SeekChanged;
        Volume.ValueChanged += VolumeChanged;
        Root.BackgroundTransition = new BrushTransition { Duration = TimeSpan.FromMilliseconds(600) };
        Resize(960, 680);
        Tint(108, 86, 175);
        player.Volume = Volume.Value / 100;
        timer.Tick += (_, _) => Refresh();
        timer.Start();
        Closed += (_, _) =>
        {
            timer.Stop();
            current = null;
            player.Dispose();
        };
    }

    private void Resize(int width, int height)
    {
        double scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96d;
        AppWindow.ResizeClient(new SizeInt32((int)(width * scale), (int)(height * scale)));
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);

    private void ToggleMini(object sender, RoutedEventArgs e)
    {
        var presenter = (OverlappedPresenter)AppWindow.Presenter;
        if (!compact)
        {
            presenter.Restore();
            regularSize = AppWindow.Size;
            Resize(420, 82);
        }
        else AppWindow.Resize(regularSize);

        compact = !compact;
        presenter.IsAlwaysOnTop = compact;
        presenter.IsMaximizable = presenter.IsResizable = !compact;
        Full.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        Mini.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OpenFiles(object sender, RoutedEventArgs e) => Load(false);
    private void OpenFolder(object sender, RoutedEventArgs e) => Load(true);

    private async void Load(bool folderMode)
    {
        if (loading) return;
        loading = true;
        try
        {
            var handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
            IReadOnlyList<StorageFile> files;
            if (folderMode)
            {
                var picker = new FolderPicker();
                picker.FileTypeFilter.Add("*");
                WinRT.Interop.InitializeWithWindow.Initialize(picker, handle);
                var folder = await picker.PickSingleFolderAsync();
                if (folder == null) return;
                files = await folder.GetFilesAsync();
            }
            else
            {
                var picker = new FileOpenPicker();
                foreach (var format in Formats) picker.FileTypeFilter.Add(format);
                WinRT.Interop.InitializeWithWindow.Initialize(picker, handle);
                files = await picker.PickMultipleFilesAsync();
                if (files.Count == 0) return;
            }

            Status.Text = "Reading music…";
            var list = new MediaPlaybackList();
            var songs = new List<Track>();
            int skipped = 0;
            foreach (var file in files.Where(f => Formats.Contains(f.FileType, StringComparer.OrdinalIgnoreCase)))
            {
                try
                {
                    var tags = await file.Properties.GetMusicPropertiesAsync();
                    var title = string.IsNullOrWhiteSpace(tags.Title) ? file.DisplayName : tags.Title;
                    var detail = string.Join(" · ", new[] { tags.Artist, tags.Album }.Where(s => !string.IsNullOrWhiteSpace(s)));
                    list.Items.Add(new MediaPlaybackItem(MediaSource.CreateFromStorageFile(file)));
                    songs.Add(new Track(file, title, detail.Length > 0 ? detail : file.FileType.TrimStart('.').ToUpperInvariant()));
                }
                catch (Exception) { skipped++; }
            }
            if (songs.Count == 0)
            {
                Status.Text = "No readable audio files found.";
                return;
            }
            var dispatcher = Root.DispatcherQueue;
            list.ItemFailed += (source, args) => dispatcher.TryEnqueue(() =>
            {
                if (source == playlist) Status.Text = "A track could not be played.";
            });
            playlist = list;
            tracks = songs;
            Queue.ItemsSource = songs;
            Heading.Text = $"Queue   ·   {songs.Count}";
            Status.Text = skipped == 0 ? "" : $"Skipped {skipped} unreadable files.";
            player.Source = list;
            player.Play();
        }
        catch (Exception error) { Status.Text = error.Message; }
        finally { loading = false; }
    }

    private void Choose(object sender, ItemClickEventArgs e)
    {
        playlist.MoveTo((uint)tracks.IndexOf((Track)e.ClickedItem));
        player.Play();
    }

    private void Play(object sender, RoutedEventArgs e)
    {
        if (tracks.Count == 0) Load(false);
        else if (player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing) player.Pause();
        else player.Play();
    }

    private void Next(object sender, RoutedEventArgs e) => Move(1);
    private void Previous(object sender, RoutedEventArgs e) => Move(-1);

    private void Move(int step)
    {
        if (tracks.Count == 0) return;
        int index = (int)playlist.CurrentItemIndex;
        playlist.MoveTo((uint)((index + step + tracks.Count) % tracks.Count));
        player.Play();
    }

    private void VolumeChanged(object sender, RangeBaseValueChangedEventArgs e) => player.Volume = e.NewValue / 100;

    private void SeekChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (!updating && player.PlaybackSession.CanSeek)
            player.PlaybackSession.Position = TimeSpan.FromSeconds(e.NewValue);
    }

    private static string Clock(TimeSpan time) => $"{(int)time.TotalMinutes}:{time.Seconds:00}";

    private void Refresh()
    {
        uint index = playlist.CurrentItemIndex;
        if (index >= tracks.Count) return;
        var track = tracks[(int)index];
        if (!ReferenceEquals(current, track))
        {
            current = track;
            Song.Text = track.Title;
            Artist.Text = track.Detail;
            Queue.SelectedIndex = (int)index;
            Queue.ScrollIntoView(track);
            _ = ShowArt(track);
        }
        var session = player.PlaybackSession;
        Icon.Symbol = SmallIcon.Symbol = session.PlaybackState == MediaPlaybackState.Playing ? Symbol.Pause : Symbol.Play;
        updating = true;
        Seek.Maximum = Math.Max(1, session.NaturalDuration.TotalSeconds);
        Seek.Value = session.Position.TotalSeconds;
        Elapsed.Text = Clock(session.Position);
        Total.Text = Clock(session.NaturalDuration);
        updating = false;
    }

    private async Task ShowArt(Track track)
    {
        Art.Source = SmallArt.Source = null;
        Tint(108, 86, 175);
        try
        {
            using var stream = await track.File.GetThumbnailAsync(ThumbnailMode.MusicView, 768);
            if (stream == null || stream.Type != ThumbnailType.Image) return;
            var image = new BitmapImage();
            await image.SetSourceAsync(stream);
            if (!ReferenceEquals(current, track)) return;
            Art.Source = SmallArt.Source = image;
            stream.Seek(0);
            var decoder = await BitmapDecoder.CreateAsync(stream);
            var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Rgba8, BitmapAlphaMode.Ignore,
                new BitmapTransform { ScaledWidth = 32, ScaledHeight = 32 },
                ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
            var data = pixels.DetachPixelData();
            int red = 0, green = 0, blue = 0, total = 0;
            for (int i = 0; i < data.Length; i += 4)
            {
                int r = data[i], g = data[i + 1], b = data[i + 2];
                int weight = 12 + Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
                red += r * weight;
                green += g * weight;
                blue += b * weight;
                total += weight;
            }
            if (total > 0 && ReferenceEquals(current, track)) Tint(red / total, green / total, blue / total);
        }
        catch (Exception error) { System.Diagnostics.Debug.WriteLine(error); }
    }

    private void Tint(int r, int g, int b)
    {
        var wash = new LinearGradientBrush { EndPoint = new Windows.Foundation.Point(.8, 1) };
        wash.GradientStops.Add(new GradientStop
        {
            Color = Color.FromArgb(255, (byte)(14 + r / 3), (byte)(14 + g / 3), (byte)(18 + b / 3))
        });
        wash.GradientStops.Add(new GradientStop { Offset = 1, Color = Color.FromArgb(255, 13, 14, 19) });
        Root.Background = wash;
        Seek.Foreground = new SolidColorBrush(Color.FromArgb(255, (byte)(135 + r * .45), (byte)(135 + g * .45), (byte)(135 + b * .45)));
    }
}
