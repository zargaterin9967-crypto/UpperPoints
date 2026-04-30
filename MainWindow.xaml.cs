using Microsoft.Toolkit.Uwp.Notifications;
using Microsoft.Web.WebView2.Wpf;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using WpfAnimatedGif;

namespace WpfApp2
{
    public partial class MainWindow : Window
    {
        private WebView2 _shopWebView;
        private DatabaseManager db;
        private ApiClient apiClient;
        private User currentUser;
        private WebView2 webView;
        private int _lastKnownBalance = 0;
        private System.Windows.Threading.DispatcherTimer _balanceTimer;
        private System.Windows.Threading.DispatcherTimer _notificationsTimer;
        private List<Notification> _notifications = new List<Notification>();                      // вместо HubConnection
        private int _unreadChatMessages = 0;
        private bool _isChatOpen = false;
        private int _lastMessageId = 0;
        private System.Windows.Threading.DispatcherTimer _chatTimer;
        private int _currentBannerId = 0;
        private string _bannerCloseFilePath;

        public MainWindow()
        {
            InitializeComponent();
            db = new DatabaseManager();
            apiClient = new ApiClient("http://127.0.0.1:5000");
            CheckIfUsersExist();

            _ = TryAutoLogin();

            _bannerCloseFilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LibreFolio", "banner_closed.json");

        }


        private void StartChatPolling()
        {
            if (_chatTimer != null) return;
            _chatTimer = new System.Windows.Threading.DispatcherTimer();
            _chatTimer.Interval = TimeSpan.FromSeconds(2); // опрос каждые 2 секунды
            _chatTimer.Tick += async (s, e) => await PollNewMessages();
            _chatTimer.Start();
        }

        private void StopChatPolling()
        {
            if (_chatTimer != null)
            {
                _chatTimer.Stop();
                _chatTimer = null;
            }
        }

        private async Task PollNewMessages()
        {
            if (currentUser == null) return;

            try
            {
                var response = await apiClient.GetChatMessagesAsync(currentUser.Token, _lastMessageId);
                if (response != null && response.messages != null)
                {
                    foreach (var msg in response.messages)
                    {
                        msg.IsCurrentUser = (msg.User == currentUser.Username);
                        _lastMessageId = msg.Id; // используем Id из сервера
                        Dispatcher.Invoke(() =>
                        {
                            ChatMessagesList.Items.Add(new
                            {
                                User = msg.User,
                                Text = msg.Text,
                                Time = msg.Time,
                                IsCurrentUser = msg.IsCurrentUser   
                            });
                            ScrollToEnd();

                            if (!_isChatOpen)
                            {
                                _unreadChatMessages++;
                                UpdateChatBadge();
                            }
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Poll error: {ex.Message}");
            }
        }

        private void ScrollToEnd()
        {
            if (ChatMessagesList.Items.Count > 0)
                ChatMessagesList.ScrollIntoView(ChatMessagesList.Items[ChatMessagesList.Items.Count - 1]);
        }

        private async void SendChatMessage_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(ChatInput.Text)) return;

            try
            {
                bool success = await apiClient.SendChatMessageAsync(currentUser.Token, ChatInput.Text);
                if (success)
                {
                    ChatInput.Clear();
                }
                else
                {
                    MessageBox.Show("Не удалось отправить сообщение.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        private void ChatInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                // Предотвращаем добавление новой строки в TextBox
                e.Handled = true;

                // Вызываем отправку сообщения
                SendChatMessage_Click(sender, e);
            }
        }

        public class BoolToMessageColorConverter : IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            {
                bool isCurrentUser = (bool)value;
                return isCurrentUser
                    ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1E90FF"))
                    : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F0F0F0"));
            }

            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            {
                throw new NotImplementedException();
            }
        }
        public class BoolToTextColorConverter : IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            {
                bool isCurrentUser = (bool)value;
                return isCurrentUser
                    ? new SolidColorBrush(Colors.White)
                    : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#333333"));
            }

            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            {
                throw new NotImplementedException();
            }
        }
        public class BoolToTimeColorConverter : IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            {
                bool isCurrentUser = (bool)value;
                return isCurrentUser
                    ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B3FFFFFF"))  // полупрозрачный белый
                    : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#888888"));
            }

            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            {
                throw new NotImplementedException();
            }
        }

        private void MinimizeWindow(object sender, RoutedEventArgs e)
        {
            this.WindowState = WindowState.Minimized;
        }

        private void MaximizeWindow(object sender, RoutedEventArgs e)
        {
            this.WindowState = this.WindowState == WindowState.Normal
                ? WindowState.Maximized
                : WindowState.Normal;
        }

        private void CloseWindow(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void OpenChatPage(object sender, RoutedEventArgs e)
        {
            if (currentUser == null) return;
            ShowPage(ChatPage);
            _isChatOpen = true;
            _unreadChatMessages = 0;
            UpdateChatBadge();

            // Запускаем опрос, если ещё не запущен
            StartChatPolling();
        }

        private void ChatButton_Click(object sender, RoutedEventArgs e)
        {
            OpenChatPage(sender, e);
        }

        private async Task TryAutoLogin()
        {
            var session = LoadSession();
            if (session != null && !string.IsNullOrEmpty(session.Token))
            {
                var balance = await apiClient.GetUserBalanceAsync(session.Token);
                if (balance.HasValue)
                {
                    currentUser = new User
                    {
                        Username = session.Username,
                        Email = session.Email,
                        Token = session.Token,
                        Balance = balance.Value
                    };
                    _lastKnownBalance = balance.Value;
                    UpdateUserProfileUI();
                    ShowMainApplication();
                    balanceBlock.Text = currentUser.Balance.ToString();
                    return;
                }
            }
            ShowLoginForm();
        }

        private bool IsBannerClosed(int bannerId)
        {
            try
            {
                if (File.Exists(_bannerCloseFilePath))
                {
                    var json = File.ReadAllText(_bannerCloseFilePath);
                    var closedId = JsonSerializer.Deserialize<int>(json);
                    return closedId == bannerId;
                }
            }
            catch { }
            return false;
        }

        private void SetBannerClosed(int bannerId)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_bannerCloseFilePath));
                var json = JsonSerializer.Serialize(bannerId);
                File.WriteAllText(_bannerCloseFilePath, json);
            }
            catch { }
        }

        private void CloseBanner_Click(object sender, RoutedEventArgs e)
        {
            if (_currentBannerId != 0)
                SetBannerClosed(_currentBannerId);
            BannerContainer.Visibility = Visibility.Collapsed;
        }

        private void CheckIfUsersExist()
        {
            if (!db.ValidateLogin("admin", "admin123"))
            {
                db.AddUser(new User
                {
                    Username = "admin",
                    Email = "admin@example.com",
                    Password = "admin123",
                    RegistrationDate = DateTime.Now
                });
            }
        }

        private async Task LoadBannerAsync()
        {
            if (currentUser == null || string.IsNullOrEmpty(currentUser.Token))
                return;

            try
            {
                var banner = await apiClient.GetBannerAsync(currentUser.Token);
                if (banner == null || banner.id == 0)
                {
                    BannerContainer.Visibility = Visibility.Collapsed;
                    return;
                }

                if (IsBannerClosed(banner.id))
                {
                    BannerContainer.Visibility = Visibility.Collapsed;
                    return;
                }

                _currentBannerId = banner.id;
                BannerContainer.Visibility = Visibility.Visible;
                BannerImage.Visibility = Visibility.Collapsed;
                BannerTextPanel.Visibility = Visibility.Collapsed;

                if (banner.type == "text")
                {
                    BannerTextPanel.Visibility = Visibility.Visible;
                    BannerTitle.Text = banner.title ?? "";
                    BannerText.Text = banner.content;
                }
                else if (banner.type == "image" || banner.type == "gif")
                {
                    BannerImage.Visibility = Visibility.Visible;

                    // Устанавливаем размеры и режим растяжения
                    BannerImage.Width = 840;
                    BannerImage.Height = 90;
                    BannerImage.Stretch = banner.stretch_mode switch
                    {
                        "Uniform" => Stretch.Uniform,
                        "UniformToFill" => Stretch.UniformToFill,
                        "Fill" => Stretch.Fill,
                        "None" => Stretch.None,
                        _ => Stretch.Uniform
                    };
                    BannerImage.StretchDirection = StretchDirection.Both;

                    var uri = new Uri(banner.content);
                    if (banner.type == "gif" && uri.AbsolutePath.EndsWith(".gif", StringComparison.OrdinalIgnoreCase))
                    {
                        var bitmap = new BitmapImage();
                        bitmap.BeginInit();
                        bitmap.UriSource = uri;
                        bitmap.CacheOption = BitmapCacheOption.OnLoad;
                        bitmap.EndInit();

                        // Ждём завершения загрузки, чтобы избежать конфликтов
                        EventHandler handler = null;
                        handler = (s, e) =>
                        {
                            bitmap.DownloadCompleted -= handler;
                            Dispatcher.Invoke(() =>
                            {
                                BannerImage.Source = null;
                                ImageBehavior.SetAnimatedSource(BannerImage, bitmap);
                            });
                        };
                        bitmap.DownloadCompleted += handler;

                        // Если изображение уже загружено (например, из кэша), событие не сработает — вызываем вручную
                        if (!bitmap.IsDownloading)
                        {
                            handler(bitmap, EventArgs.Empty);
                        }
                    }
                    else
                    {
                        BannerImage.Source = new BitmapImage(uri);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Load banner error: {ex.Message}");
                BannerContainer.Visibility = Visibility.Collapsed;
            }
        }




        // ======================= ЧАТ через SocketIO =======================









        private void UpdateChatBadge()
        {
            if (_unreadChatMessages > 0)
            {
                ChatBadge.Text = _unreadChatMessages.ToString();
                ChatBadge.Visibility = Visibility.Visible;
            }
            else
            {
                ChatBadge.Visibility = Visibility.Collapsed;
            }
        }











        // ======================= КОНЕЦ ЧАТА =======================

        private async void LoadShopInWebView()
        {
            if (currentUser == null || string.IsNullOrEmpty(currentUser.Token))
                return;

            string autoLoginUrl = $"http://127.0.0.1:5000/auto_login?token={currentUser.Token}";

            try
            {
                if (_shopWebView != null)
                {
                    _shopWebView.Dispose();
                    _shopWebView = null;
                }

                ShopBorder.Child = null;
                _shopWebView = new WebView2();
                _shopWebView.HorizontalAlignment = HorizontalAlignment.Stretch;
                _shopWebView.VerticalAlignment = VerticalAlignment.Stretch;
                _shopWebView.Margin = new Thickness(0);
                ShopBorder.Child = _shopWebView;

                await _shopWebView.EnsureCoreWebView2Async(null);

                if (_shopWebView.CoreWebView2 != null)
                {
                    _shopWebView.CoreWebView2.Settings.IsStatusBarEnabled = false;
                    _shopWebView.CoreWebView2.Settings.AreDefaultScriptDialogsEnabled = true;
                    _shopWebView.CoreWebView2.Settings.IsScriptEnabled = true;

                    _shopWebView.CoreWebView2.NewWindowRequested += (s, e) =>
                    {
                        e.Handled = true;
                        _shopWebView.CoreWebView2.Navigate(e.Uri);
                    };

                    _shopWebView.CoreWebView2.NavigationCompleted += async (sender, args) =>
                    {
                        if (args.IsSuccess)
                        {
                            string currentUrl = _shopWebView.CoreWebView2.Source;
                            if (currentUrl.Contains("/tests") || currentUrl.Contains("/dashboard"))
                            {
                                _shopWebView.CoreWebView2.Navigate("http://127.0.0.1:5000/shop");
                            }
                            else
                            {
                                string script = @"
                            var header = document.querySelector('header');
                            if (header) header.remove();
                        ";
                                await _shopWebView.CoreWebView2.ExecuteScriptAsync(script);
                            }
                        }
                    };

                    _shopWebView.CoreWebView2.Navigate(autoLoginUrl);
                }
                else
                {
                    MessageBox.Show("WebView2 не удалось инициализировать", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при загрузке магазина: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void AchievementsTabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (AchievementsTabControl.SelectedIndex == 1)
            {
                LoadShopInWebView();
            }
        }

        private void SwitchToLoginMode(object sender, RoutedEventArgs e)
        {
            LoginModeBtn.Foreground = new SolidColorBrush(Color.FromRgb(30, 144, 255));
            RegisterModeBtn.Foreground = new SolidColorBrush(Color.FromRgb(117, 117, 117));
            LoginUnderline.Background = new SolidColorBrush(Color.FromRgb(30, 144, 255));
            RegisterUnderline.Background = new SolidColorBrush(Color.FromRgb(220, 220, 220));
            LoginPanel.Visibility = Visibility.Visible;
            RegisterPanel.Visibility = Visibility.Collapsed;
            LoginErrorText.Text = "";
        }

        private void SwitchToRegisterMode(object sender, RoutedEventArgs e)
        {
            LoginModeBtn.Foreground = new SolidColorBrush(Color.FromRgb(117, 117, 117));
            RegisterModeBtn.Foreground = new SolidColorBrush(Color.FromRgb(30, 144, 255));
            LoginUnderline.Background = new SolidColorBrush(Color.FromRgb(220, 220, 220));
            RegisterUnderline.Background = new SolidColorBrush(Color.FromRgb(30, 144, 255));
            LoginPanel.Visibility = Visibility.Collapsed;
            RegisterPanel.Visibility = Visibility.Visible;
            LoginErrorText.Text = "";
        }

        private async void LoginButton_Click(object sender, RoutedEventArgs e)
        {
            string username = loginUsername.Text.Trim();
            string password = loginPassword.Password.Trim();

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                LoginErrorText.Text = "Заполните все поля";
                return;
            }

            try
            {
                var apiResponse = await apiClient.LoginAsync(username, password);
                if (apiResponse != null)
                {
                    currentUser = new User
                    {
                        Username = username,
                        Email = apiResponse.email,
                        Token = apiResponse.token,
                        Balance = apiResponse.balance
                    };
                    SaveSession(new SessionData
                    {
                        Token = apiResponse.token,
                        Username = username,
                        Email = currentUser.Email,
                        Balance = apiResponse.balance
                    });
                    _lastKnownBalance = currentUser.Balance;
                    UpdateUserProfileUI();
                    ShowMainApplication();
                    balanceBlock.Text = currentUser.Balance.ToString();
                    new ToastContentBuilder().AddText("Вход выполнен успешно!").Show();
                }
                else
                {
                    LoginErrorText.Text = "Неверное имя пользователя или пароль";
                }
            }
            catch (Exception ex)
            {
                LoginErrorText.Text = $"Ошибка: {ex.Message}";
            }
        }

        private async void RegisterButton_Click(object sender, RoutedEventArgs e)
        {
            string username = regUsername.Text.Trim();
            string email = regEmail.Text.Trim();
            string password = regPassword.Password.Trim();
            string confirm = regConfirmPassword.Password.Trim();

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            {
                LoginErrorText.Text = "Заполните все поля";
                return;
            }
            if (password != confirm)
            {
                LoginErrorText.Text = "Пароли не совпадают";
                return;
            }

            try
            {
                var apiResponse = await apiClient.RegisterAsync(username, email, password);
                if (apiResponse != null)
                {
                    currentUser = new User
                    {
                        Username = username,
                        Email = email,
                        Token = apiResponse.token,
                        Balance = apiResponse.balance
                    };
                    SaveSession(new SessionData
                    {
                        Token = apiResponse.token,
                        Username = username,
                        Email = email,
                        Balance = apiResponse.balance
                    });
                    _lastKnownBalance = currentUser.Balance;
                    UpdateUserProfileUI();
                    ShowMainApplication();
                    balanceBlock.Text = currentUser.Balance.ToString();
                    new ToastContentBuilder().AddText("Регистрация выполнена успешно!").Show();
                }
                else
                {
                    LoginErrorText.Text = "Ошибка регистрации. Возможно, пользователь уже существует";
                }
            }
            catch (Exception ex)
            {
                LoginErrorText.Text = $"Ошибка: {ex.Message}";
            }
        }

        private void ShowMainApplication()
        {
            reg.Visibility = Visibility.Collapsed;
            Up.Visibility = Visibility.Visible;
            main.Visibility = Visibility.Visible;
            ShowMainScreen();
            StartNotificationsTimer();
            StartBalanceMonitoring();
            _ = LoadBannerAsync();
            
        }

        private void ShowMainScreen()
        {
            MainScreen.Visibility = Visibility.Visible;
            BackButton.Visibility = Visibility.Collapsed;
            ButtonOpen.Visibility = Visibility.Visible;
            
        }
        private void StartBalanceMonitoring()
        {
            if (_balanceTimer != null) return;
            _balanceTimer = new System.Windows.Threading.DispatcherTimer();
            _balanceTimer.Interval = TimeSpan.FromSeconds(5); // проверка каждые 5 секунд
            _balanceTimer.Tick += async (s, e) => await CheckBalanceAndNotify();
            _balanceTimer.Start();
        }

        private void TasksButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentUser != null)
            {
                OpenBrowserWithTests();
            }
            else
            {
                MessageBox.Show("Please login first");
            }
        }

        private void StopBalanceMonitoring()
        {
            _balanceTimer?.Stop();
            _balanceTimer = null;
        }

        private async void OpenBrowserWithTests()
        {
            if (currentUser != null && !string.IsNullOrEmpty(currentUser.Token))
            {
                string url = $"http://127.0.0.1:5000/auto_login?token={currentUser.Token}";

                try
                {
                    ShowPage(TasksPage);
                    var border = (Border)TasksPage.Children[0];

                    if (border.Child != null)
                    {
                        if (border.Child is WebView2 oldWebView)
                        {
                            oldWebView.Dispose();
                        }
                        border.Child = null;
                    }

                    webView = new WebView2();
                    webView.HorizontalAlignment = HorizontalAlignment.Stretch;
                    webView.VerticalAlignment = VerticalAlignment.Stretch;
                    webView.Margin = new Thickness(0);
                    border.Child = webView;
                    await CheckBalanceAndNotify();
                    await webView.EnsureCoreWebView2Async(null);

                    if (webView.CoreWebView2 != null)
                    {
                        webView.CoreWebView2.Settings.IsStatusBarEnabled = false;
                        webView.CoreWebView2.Settings.AreDefaultScriptDialogsEnabled = true;
                        webView.CoreWebView2.Settings.IsScriptEnabled = true;

                        webView.CoreWebView2.NewWindowRequested += (s, e) =>
                        {
                            e.Handled = true;
                            webView.CoreWebView2.Navigate(e.Uri);
                        };

                        webView.CoreWebView2.Navigate(url);

                        webView.CoreWebView2.NavigationCompleted += async (sender, args) =>
                        {
                            if (args.IsSuccess)
                            {
                                string script = @"
                            var header = document.querySelector('header');
                            if (header) {
                                header.remove();
                            }
                        ";
                                await webView.CoreWebView2.ExecuteScriptAsync(script);
                            }
                        };
                    }
                    else
                    {
                        MessageBox.Show("WebView2 не удалось инициализировать", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ошибка: {ex.Message}\n\nУбедитесь, что WebView2 установлен.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void ShowHelpDialog(object sender, RoutedEventArgs e)
        {
            string message = "LibreFolio Platform Preview\n\n" +
                             "Версия: 0.9 (Snapshot)\n" +
                             "Проект находится на стадии разработки и тестирования.\n\n" +
                             "Возможности:\n" +
                             "• Прохождение тестов с начислением баллов\n" +
                             "• Магазин мерча (заявки на получение)\n" +
                             "• Достижения за накопление баллов\n" +
                             "• Портфолио достижений\n\n" +
                             "Все данные и функционал могут изменяться в следующих версиях.\n" +
                             "Следите за обновлениями!";
            MessageBox.Show(message, "О приложении", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private readonly string sessionFilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LibreFolio", "session.json");

        private void SaveSession(SessionData session)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(sessionFilePath));
                string json = JsonSerializer.Serialize(session, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(sessionFilePath, json);
            }
            catch (Exception ex) { Debug.WriteLine($"SaveSession error: {ex.Message}"); }
        }

        private SessionData LoadSession()
        {
            try
            {
                if (File.Exists(sessionFilePath))
                {
                    string json = File.ReadAllText(sessionFilePath);
                    return JsonSerializer.Deserialize<SessionData>(json);
                }
            }
            catch (Exception ex) { Debug.WriteLine($"LoadSession error: {ex.Message}"); }
            return null;
        }

        private void DeleteSession()
        {
            try { if (File.Exists(sessionFilePath)) File.Delete(sessionFilePath); }
            catch { }
        }

        private void AchievementsButton_Click(object sender, RoutedEventArgs e)
        {
            ShowPage(AchievementsPage);
            UpdateAchievements();
        }

        private void UpdateAchievements()
        {
            if (currentUser == null) return;

            var achievements = new ObservableCollection<Achievement>
            {
                new Achievement { Title = "Новичок", Description = "Набрать 100 баллов", RequiredBalance = 100, IconKind = "School", CurrentBalance = currentUser.Balance, IsUnlocked = currentUser.Balance >= 100 },
                new Achievement { Title = "Любознательный", Description = "Набрать 500 баллов", RequiredBalance = 500, IconKind = "Star", CurrentBalance = currentUser.Balance, IsUnlocked = currentUser.Balance >= 500 },
                new Achievement { Title = "Эксперт", Description = "Набрать 1000 баллов", RequiredBalance = 1000, IconKind = "Crown", CurrentBalance = currentUser.Balance, IsUnlocked = currentUser.Balance >= 1000 },
                new Achievement { Title = "Мастер", Description = "Набрать 5000 баллов", RequiredBalance = 5000, IconKind = "Trophy", CurrentBalance = currentUser.Balance, IsUnlocked = currentUser.Balance >= 5000 },
                new Achievement { Title = "Легенда", Description = "Набрать 10000 баллов", RequiredBalance = 10000, IconKind = "Diamond", CurrentBalance = currentUser.Balance, IsUnlocked = currentUser.Balance >= 10000 }
            };

            // Привязка данных к ListView (если вы используете ListView, а не ItemsControl)
            // В вашем XAML достижения отображаются через ItemsControl, поэтому эту коллекцию нужно присвоить.
            // Если используется ItemsControl, то нужно задать ItemsSource. В вашем XAML я вижу ItemsControl с привязкой {Binding Achievements}.
            // Установим DataContext для этой страницы или прямо присвоим свойство Achievements.
            // Проще всего создать свойство Achievements в MainWindow и установить его.
            // Но для простоты оставим как есть, а в XAML нужно будет привязать к свойству Achievements.
            // Если у вас не работает отображение достижений, замените ItemsControl на ListView и присвойте ItemsSource.
            // В текущем XAML у вас ItemsControl внутри UniformGrid, который привязан к {Binding Achievements}.
            // Добавим свойство в класс:
            // public ObservableCollection<Achievement> Achievements { get; set; }
            // и присвоим его.
            Achievements = achievements;
        }

        // Свойство для привязки достижений (если нужно)
        public ObservableCollection<Achievement> Achievements { get; set; } = new ObservableCollection<Achievement>();

        private void PortfolioButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentUser == null)
            {
                MessageBox.Show("Please login first");
                return;
            }

            ShowPage(PortfolioPage);

            string url = $"http://10.123.199.99:8084/auto_login.php?" +
                         $"token={Uri.EscapeDataString(currentUser.Token)}" +
                         $"&email={Uri.EscapeDataString(currentUser.Email)}" +
                         $"&name={Uri.EscapeDataString(currentUser.Username)}";

            if (PortfolioWebView.CoreWebView2 == null)
            {
                PortfolioWebView.EnsureCoreWebView2Async(null).ContinueWith(_ =>
                {
                    Dispatcher.Invoke(() =>
                    {
                        PortfolioWebView.CoreWebView2.Navigate(url);
                    });
                });
            }
            else
            {
                PortfolioWebView.CoreWebView2.Navigate(url);
            }
        }

        private void ShowPage(Grid page)
        {
            MainScreen.Visibility = Visibility.Collapsed;
            TasksPage.Visibility = Visibility.Collapsed;
            AchievementsPage.Visibility = Visibility.Collapsed;
            PortfolioPage.Visibility = Visibility.Collapsed;
            ChatPage.Visibility = Visibility.Collapsed;

            page.Visibility = Visibility.Visible;
            balanceBlock.Visibility = Visibility.Hidden;
            ButtonOpen.Visibility = Visibility.Hidden;
            BackButton.Visibility = Visibility.Visible;
            coinImage.Visibility = Visibility.Hidden;
            
            if (page == TasksPage)
            {
                page.HorizontalAlignment = HorizontalAlignment.Stretch;
                page.VerticalAlignment = VerticalAlignment.Stretch;
            }
            if (page == ChatPage)
            {
                _isChatOpen = true;
                _unreadChatMessages = 0;
                UpdateChatBadge();
            }
            else
            {
                _isChatOpen = false;
            }

            if (page != ChatPage && _chatTimer != null)
            {
                StopChatPolling();
            }
        }

        private async void BackButton_Click(object sender, RoutedEventArgs e)
        {
            AchievementsPage.Visibility = Visibility.Collapsed;
            PortfolioPage.Visibility = Visibility.Collapsed;
            TasksPage.Visibility = Visibility.Collapsed;
            ChatPage.Visibility = Visibility.Collapsed;
            balanceBlock.Visibility = Visibility.Visible;
            coinImage.Visibility = Visibility.Visible;
            BackButton.Visibility = Visibility.Hidden;
            ShowMainScreen();
            CheckBalanceAndNotify();

            if (currentUser != null && !string.IsNullOrEmpty(currentUser.Token))
            {
                var newBalance = await apiClient.GetUserBalanceAsync(currentUser.Token);
                if (newBalance.HasValue)
                {
                    currentUser.Balance = newBalance.Value;
                    balanceBlock.Text = currentUser.Balance.ToString();
                }
            }

            if (webView != null)
            {
                var border = (Border)TasksPage.Children[0];
                border.Child = null;
                webView.Dispose();
                webView = null;
            }
        }

        // Конвертер: true -> Right, false -> Left
        public class BoolToHorizontalAlignmentConverter : IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            {
                return (value is bool b && b) ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            }
            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotImplementedException();
        }



        // Конвертер: true -> Collapsed, false -> Visible (для имени пользователя)
        public class BoolToVisibilityInverseConverter : IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            {
                return (value is bool b && b) ? Visibility.Collapsed : Visibility.Visible;
            }
            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotImplementedException();
        }


        public void MarkInvalid(Control control)
        {
            control.ToolTip = "Это поле введено некорректно";
            control.BorderBrush = Brushes.Red;
        }

        public void TrueEnter(Control control)
        {
            control.BorderBrush = Brushes.Green;
        }

        private void Open122222(object sender, RoutedEventArgs e)
        {
            GridBackground.Visibility = Visibility.Visible;
        }

        private void Open454564564(object sender, RoutedEventArgs e)
        {
            GridBackground.Visibility = Visibility.Hidden;
        }

        private void returnInMain(object sender, RoutedEventArgs e)
        {
            var storyboard = (Storyboard)FindResource("CloseMenu");
            storyboard.Begin();
            GridBackground.Visibility = Visibility.Hidden;
            ShowMainScreen();
        }

        private void background_click(object sender, RoutedEventArgs e)
        {
            GridBackground.Visibility = Visibility.Hidden;
        }

        protected override void OnClosed(EventArgs e)
        {
            StopBalanceMonitoring();
            base.OnClosed(e);
        }

        private async Task<bool> CheckBalanceAndNotify()
        {
            if (currentUser == null || string.IsNullOrEmpty(currentUser.Token))
                return false;

            try
            {
                var newBalance = await apiClient.GetUserBalanceAsync(currentUser.Token);

                // ОТЛАДКА
                Debug.WriteLine($"CheckBalance: oldBalance={currentUser.Balance}, newBalance={newBalance}, _lastKnownBalance={_lastKnownBalance}");

                if (newBalance.HasValue)
                {
                    int oldBalance = currentUser.Balance;
                    int difference = newBalance.Value - oldBalance;

                    if (difference != 0)
                    {
                        Debug.WriteLine($"Balance changed! Difference: {difference}");
                    }

                    currentUser.Balance = newBalance.Value;
                    balanceBlock.Text = currentUser.Balance.ToString();

                    if (difference > 0)
                    {
                        var toast = new ToastContentBuilder()
                            .AddText("💰 Баллы получены!")
                            .AddText($"Вы получили +{difference} баллов")
                            .AddText($"Текущий баланс: {currentUser.Balance} баллов");

                        if (difference >= 1000) toast.AddText("🎉 Отличный результат!");
                        else if (difference >= 500) toast.AddText("🌟 Хорошая работа!");
                        else if (difference >= 100) toast.AddText("👍 Неплохо!");

                        toast.Show();

                        // Обновляем достижения
                        if (AchievementsPage.Visibility == Visibility.Visible)
                        {
                            UpdateAchievements();
                        }

                        _lastKnownBalance = currentUser.Balance;
                        return true;
                    }
                    else if (difference < 0)
                    {
                        new ToastContentBuilder()
                            .AddText("📉 Баланс уменьшен")
                            .AddText($"Списано: {Math.Abs(difference)} баллов")
                            .AddText($"Текущий баланс: {currentUser.Balance} баллов")
                            .Show();
                    }

                    _lastKnownBalance = currentUser.Balance;
                }
                return false;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Ошибка при проверке баланса: {ex.Message}");
                return false;
            }
        }

        private void ShowLoginForm()
        {
            reg.Visibility = Visibility.Visible;
            Up.Visibility = Visibility.Collapsed;
            main.Visibility = Visibility.Collapsed;
            LoginErrorText.Text = "";
        }

        private async void Logout_Click(object sender, RoutedEventArgs e)
        {
            StopBalanceMonitoring();
            StopNotificationsTimer();
            StopChatPolling();
            reg.Visibility = Visibility.Visible;
            Up.Visibility = Visibility.Collapsed;
            main.Visibility = Visibility.Collapsed;
            ShowMainScreen();
        }



        private void StartNotificationsTimer()
        {
            _notificationsTimer = new System.Windows.Threading.DispatcherTimer();
            _notificationsTimer.Interval = TimeSpan.FromSeconds(30);
            _notificationsTimer.Tick += async (s, e) => await UpdateNotificationsCount();
            _notificationsTimer.Start();
        }

        private void StopNotificationsTimer()
        {
            _notificationsTimer?.Stop();
            _notificationsTimer = null;
        }

        private async Task UpdateNotificationsCount()
        {
            if (currentUser == null || string.IsNullOrEmpty(currentUser.Token))
                return;

            var notifications = await apiClient.GetNotificationsAsync(currentUser.Token);
            _notifications = notifications;
            var count = notifications.Count;
            Dispatcher.Invoke(() =>
            {
                if (count > 0)
                {
                    NotificationBadge.Text = count.ToString();
                    NotificationBadge.Visibility = Visibility.Visible;
                }
                else
                {
                    NotificationBadge.Visibility = Visibility.Collapsed;
                }
            });
        }

        private async void BellButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentUser != null && !string.IsNullOrEmpty(currentUser.Token))
            {
                var notifications = await apiClient.GetNotificationsAsync(currentUser.Token);
                _notifications = notifications;
                NotificationsList.ItemsSource = notifications;
            }
            NotificationsPopup.IsOpen = true;
        }

        private void UpdateUserProfileUI()
        {
            if (currentUser == null) return;

            if (ProfileNameTextBlock != null)
                ProfileNameTextBlock.Text = currentUser.Username;

            if (ProfileEmailTextBlock != null)
                ProfileEmailTextBlock.Text = currentUser.Email;

            if (profile_view != null && AvatarText != null)
            {
                Random rnd = new Random(currentUser.Username.GetHashCode());
                byte r = (byte)(rnd.Next(50, 200));
                byte g = (byte)(rnd.Next(50, 200));
                byte b = (byte)(rnd.Next(50, 200));

                profile_view.Fill = new SolidColorBrush(Color.FromRgb(r, g, b));
                AvatarText.Text = currentUser.Username[0].ToString().ToUpper();
            }
        }
    }
}