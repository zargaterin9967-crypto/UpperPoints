using System;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Web.WebView2.Wpf;
using System.Collections.ObjectModel;

namespace WpfApp2
{
    public partial class MainWindow : Window
    {
        private DatabaseManager db;
        private ApiClient apiClient;
        private User currentUser;
        private Microsoft.Web.WebView2.Wpf.WebView2 webView;

        public MainWindow()
        {
            InitializeComponent();
            db = new DatabaseManager();
            apiClient = new ApiClient("http://localhost:5000");
            CheckIfUsersExist();

            CheckWebView2Availability();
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

        private async void sub_auth(object sender, EventArgs e)
        {
            string username_text = username.Text.Trim();
            string email_text = email.Text.Trim();
            string pass_text = password.Password.Trim();

            // Базовая валидация
            if (string.IsNullOrEmpty(username_text) || username_text.Length < 3)
            {
                MessageBox.Show("Username must be at least 3 characters");
                MarkInvalid(username);
                return;
            }

            if (string.IsNullOrEmpty(email_text) || !email_text.Contains("@"))
            {
                MessageBox.Show("Invalid email");
                MarkInvalid(email);
                return;
            }

            try
            {
                // 1. Регистрация/авторизация через API
                var apiResponse = await apiClient.RegisterOrLoginAsync(username_text, email_text);

                if (apiResponse != null)
                {
                    // 2. Сохраняем пользователя
                    currentUser = new User
                    {
                        Username = username_text,
                        Email = email_text,
                        Password = pass_text,
                        RegistrationDate = DateTime.Now,
                        Token = apiResponse.token,
                        Balance = apiResponse.balance
                    };

                    db.AddUser(currentUser);

                    // 3. Обновляем UI
                    UpdateUserProfileUI();

                    // 4. Показываем главное приложение
                    ShowMainApplication();
                    balanceBlock.Text = currentUser.Balance.ToString();
                    MessageBox.Show($"Привет {username_text}! На счёте: {currentUser.Balance} баллов");
                    
                }
                else
                {
                    MessageBox.Show("Failed to connect to server");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}");
            }
        }

        private void ShowMainApplication()
        {
            reg.Visibility = Visibility.Collapsed;
            Up.Visibility = Visibility.Visible;
            main.Visibility = Visibility.Visible;
            ShowMainScreen();
        }

        private void ShowMainScreen()
        {
            // Показываем главный экран
            MainScreen.Visibility = Visibility.Visible;
            BackButton.Visibility = Visibility.Collapsed;
            ButtonOpen.Visibility = Visibility.Visible;
        }

        private void TasksButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentUser != null)
            {
                // Открываем браузер с тестами
                OpenBrowserWithTests();
            }
            else
            {
                MessageBox.Show("Please login first");
            }
        }

        private async void OpenBrowserWithTests()
        {
            if (currentUser != null && !string.IsNullOrEmpty(currentUser.Token))
            {
                string url = $"http://localhost:5000/auto_login?token={currentUser.Token}";

                try
                {
                    // Показываем страницу задач
                    ShowPage(TasksPage);

                    var border = (Border)TasksPage.Children[0];

                    // Очищаем предыдущий WebView если есть
                    if (border.Child != null)
                    {
                        if (border.Child is WebView2 oldWebView)
                        {
                            oldWebView.Dispose();
                        }
                        border.Child = null;
                    }

                    // Создаем новый WebView2
                    webView = new Microsoft.Web.WebView2.Wpf.WebView2();

                    // Устанавливаем размеры
                    webView.HorizontalAlignment = HorizontalAlignment.Stretch;
                    webView.VerticalAlignment = VerticalAlignment.Stretch;
                    webView.Margin = new Thickness(0);

                    // Добавляем WebView2 в Border ДО инициализации
                    border.Child = webView;

                    // Инициализируем WebView2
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

                        // Загружаем URL
                        webView.CoreWebView2.Navigate(url);

                        // Показываем сообщение об успешной загрузке
                        MessageBox.Show($"Загрузка страницы: {url}", "Информация", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        MessageBox.Show("WebView2 не удалось инициализировать", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ошибка: {ex.Message}\n\nУбедитесь, что WebView2 установлен: https://developer.microsoft.com/en-us/microsoft-edge/webview2/",
                        "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async void CheckWebView2Availability()
        {
            try
            {
                var env = await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync();
                MessageBox.Show("WebView2 доступен", "Информация", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"WebView2 не установлен: {ex.Message}\n\nСкачайте с: https://developer.microsoft.com/en-us/microsoft-edge/webview2/",
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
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
        new Achievement
        {
            Title = "Новичок",
            Description = "Набрать 100 баллов",
            RequiredBalance = 100,
            IconKind = "School",
            CurrentBalance = currentUser.Balance,
            IsUnlocked = currentUser.Balance >= 100
        },
        new Achievement
        {
            Title = "Любознательный",
            Description = "Набрать 500 баллов",
            RequiredBalance = 500,
            IconKind = "Star",
            CurrentBalance = currentUser.Balance,
            IsUnlocked = currentUser.Balance >= 500
        },
        new Achievement
        {
            Title = "Эксперт",
            Description = "Набрать 1000 баллов",
            RequiredBalance = 1000,
            IconKind = "Crown",
            CurrentBalance = currentUser.Balance,
            IsUnlocked = currentUser.Balance >= 1000
        },
        new Achievement
        {
            Title = "Мастер",
            Description = "Набрать 5000 баллов",
            RequiredBalance = 5000,
            IconKind = "Trophy",
            CurrentBalance = currentUser.Balance,
            IsUnlocked = currentUser.Balance >= 5000
        },
        new Achievement
        {
            Title = "Легенда",
            Description = "Набрать 10000 баллов",
            RequiredBalance = 10000,
            IconKind = "Diamond",
            CurrentBalance = currentUser.Balance,
            IsUnlocked = currentUser.Balance >= 10000
        }
    };

            AchievementsListView.ItemsSource = achievements;
        }


        private void PortfolioButton_Click(object sender, RoutedEventArgs e)
        {
            ShowPage(PortfolioPage);
        }

        private void ShowPage(Grid page)
        {
            MainScreen.Visibility = Visibility.Collapsed;
            TasksPage.Visibility = Visibility.Collapsed;
            AchievementsPage.Visibility = Visibility.Collapsed;
            PortfolioPage.Visibility = Visibility.Collapsed;

            page.Visibility = Visibility.Visible;
            balanceBlock.Visibility = Visibility.Hidden;
            ButtonOpen.Visibility = Visibility.Hidden;
            BackButton.Visibility = Visibility.Visible;
            coinImage.Visibility = Visibility.Hidden;

            // Если это страница задач, убеждаемся что она растянута
            if (page == TasksPage)
            {
                page.HorizontalAlignment = HorizontalAlignment.Stretch;
                page.VerticalAlignment = VerticalAlignment.Stretch;
            }
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            AchievementsPage.Visibility = Visibility.Collapsed;
            PortfolioPage.Visibility = Visibility.Collapsed;
            TasksPage.Visibility = Visibility.Collapsed;
            balanceBlock.Visibility = Visibility.Visible;
            coinImage.Visibility = Visibility.Visible;

            // Очищаем WebView2, чтобы освободить память
            if (webView != null)
            {
                var border = (Border)TasksPage.Children[0];
                border.Child = null;
                webView.Dispose();
                webView = null;
            }

            ShowMainScreen();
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

        private void Logout_Click(object sender, RoutedEventArgs e)
        {
            // Возвращаемся к форме входа
            reg.Visibility = Visibility.Visible;
            Up.Visibility = Visibility.Collapsed;
            main.Visibility = Visibility.Collapsed;

            // Очищаем поля
            username.Text = "";
            email.Text = "";
            password.Password = "";
            currentUser = null;

            // Возвращаем на главный экран
            ShowMainScreen();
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
                // Генерируем цвет на основе имени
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