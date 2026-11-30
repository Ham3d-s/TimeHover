using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TimeHover
{
    public static class AboutCreatorBuilder
    {
        public const string AppVersion = "v1.0.0";
        public const string TelegramUrl = "https://t.me/Ham3d_Note";
        public const string GitHubUrl = "https://github.com/Ham3d-s";

        public static StackPanel BuildAboutPanel()
        {
            StackPanel root = new StackPanel();

            // Header title + emerald version badge (matching reference screenshot)
            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            header.Children.Add(new TextBlock
            {
                Text = "معرفی TimeHover و سازنده اثر",
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = Brush("#F8FAFC"),
                VerticalAlignment = VerticalAlignment.Center
            });

            Border verBadge = new Border
            {
                CornerRadius = new CornerRadius(7),
                Background = Brush("#1E10B981"),
                BorderBrush = Brush("#5510B981"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 2, 8, 2),
                VerticalAlignment = VerticalAlignment.Center
            };
            verBadge.Child = new TextBlock
            {
                Text = AppVersion,
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brush("#34D399"),
                FlowDirection = FlowDirection.LeftToRight
            };
            Grid.SetColumn(verBadge, 1);
            header.Children.Add(verBadge);
            root.Children.Add(header);

            // Creator Profile Card (matching screenshot layout: portrait right, bio + buttons left)
            Border profileCard = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = Brush("#14FFFFFF"),
                BorderBrush = Brush("#22FFFFFF"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(13, 13, 13, 13),
                Margin = new Thickness(0, 0, 0, 10)
            };

            StackPanel profileStack = new StackPanel();

            Grid topProfile = new Grid();
            topProfile.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topProfile.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Portrait container with warm gold border + ARCHITECT badge at bottom
            Grid avatarHost = new Grid
            {
                Width = 76,
                Height = 82,
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Top
            };

            Border avatarFrame = new Border
            {
                Width = 74,
                Height = 74,
                CornerRadius = new CornerRadius(14),
                BorderBrush = Brush("#B88A44"),
                BorderThickness = new Thickness(1.6),
                Background = Brush("#0B0F19"),
                VerticalAlignment = VerticalAlignment.Top,
                ClipToBounds = true
            };

            BitmapImage portrait = LoadCreatorPortrait();
            if (portrait != null)
            {
                avatarFrame.Child = new Image
                {
                    Source = portrait,
                    Stretch = Stretch.UniformToFill
                };
            }
            else
            {
                avatarFrame.Child = new TextBlock
                {
                    Text = "HS",
                    FontSize = 22,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brush("#F8FAFC"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }
            avatarHost.Children.Add(avatarFrame);

            Border archBadge = new Border
            {
                CornerRadius = new CornerRadius(7),
                Background = Brush("#E6064E3B"),
                BorderBrush = Brush("#10B981"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(7, 1.5, 7, 1.5),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom
            };
            archBadge.Child = new TextBlock
            {
                Text = "ARCHITECT",
                FontSize = 8,
                FontWeight = FontWeights.Bold,
                Foreground = Brush("#6EE7B7"),
                FlowDirection = FlowDirection.LeftToRight
            };
            avatarHost.Children.Add(archBadge);

            Grid.SetColumn(avatarHost, 0);
            topProfile.Children.Add(avatarHost);

            // Name, role badge, bio
            StackPanel infoStack = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
            infoStack.Children.Add(new TextBlock
            {
                Text = "حامد صالحی (Hamed Salehi)",
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = Brush("#FFFFFF")
            });

            Border roleBadge = new Border
            {
                CornerRadius = new CornerRadius(6),
                Background = Brush("#22B88A44"),
                BorderBrush = Brush("#55B88A44"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(7, 2, 7, 2),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 4, 0, 6)
            };
            roleBadge.Child = new TextBlock
            {
                Text = "Creator & Security Researcher",
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brush("#F59E0B"),
                FlowDirection = FlowDirection.LeftToRight
            };
            infoStack.Children.Add(roleBadge);

            infoStack.Children.Add(new TextBlock
            {
                Text = "طراح و توسعه‌دهنده TimeHover؛ دستیار فوق‌سبک و هوشمند دسکتاپ برای کاربران ایرانی با تمرکز بر سرعت، زیبایی، پایداری و حفظ حریم خصوصی.",
                FontSize = 10.8,
                Foreground = Brush("#CBD5E1"),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Justify,
                LineHeight = 17
            });

            Grid.SetColumn(infoStack, 1);
            topProfile.Children.Add(infoStack);
            profileStack.Children.Add(topProfile);

            // Action Buttons (Telegram & GitHub side by side matching reference screenshot)
            Grid linkBtns = new Grid { Margin = new Thickness(0, 11, 0, 0) };
            linkBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            linkBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            linkBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Button tgBtn = CreateSocialButton("تلگرام", "#142E42", "#2838BDF8", "#7DD3FC", TelegramUrl);
            Grid.SetColumn(tgBtn, 0);
            linkBtns.Children.Add(tgBtn);

            Button ghBtn = CreateSocialButton("گیت هاب", "#161B26", "#2AFFFFFF", "#E2E8F0", GitHubUrl);
            Grid.SetColumn(ghBtn, 2);
            linkBtns.Children.Add(ghBtn);

            profileStack.Children.Add(linkBtns);
            profileCard.Child = profileStack;
            root.Children.Add(profileCard);

            // Key Features Summary Card
            Border featCard = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = Brush("#10FFFFFF"),
                BorderBrush = Brush("#1CFFFFFF"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 10)
            };
            StackPanel featStack = new StackPanel();
            featStack.Children.Add(new TextBlock
            {
                Text = "امکانات کلیدی TimeHover",
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brush("#34D399"),
                Margin = new Thickness(0, 0, 0, 5)
            });

            string[] features = new string[]
            {
                "• تقویم زنده شمسی، قمری و میلادی متصل به time.ir با پشتیبانی چندمانیتوره",
                "• میانگین لحظه‌ای تتر از ۵ صرافی معتبر بدون نیاز به توکن",
                "• آب‌وهوا (فعلی/سردترین/گرم‌ترین) و شاخص آلودگی هوا (AQI) از منابع ایرانی و جهانی",
                "• استعلام خاموشی برق من، OTP درون‌برنامه‌ای، هشدار صوتی و هایبرنت هوشمند",
                "• تشخیص هوشمند تعطیلات متصل و فرصت‌های سفر با مرخصی در ۲۰ روز آینده"
            };
            for (int i = 0; i < features.Length; i++)
            {
                featStack.Children.Add(new TextBlock
                {
                    Text = features[i],
                    FontSize = 10.5,
                    Foreground = Brush("#CBD5E1"),
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Justify,
                    LineHeight = 17,
                    Margin = new Thickness(0, 0, 0, (i == features.Length - 1) ? 0 : 3)
                });
            }
            featCard.Child = featStack;
            root.Children.Add(featCard);

            // BSAL-1.0 License Card
            Border licCard = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = Brush("#12F59E0B"),
                BorderBrush = Brush("#30F59E0B"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10, 12, 10)
            };
            StackPanel licStack = new StackPanel();

            Grid licHeader = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            licHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            licHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            licHeader.Children.Add(new TextBlock
            {
                Text = "مجوز انتشار، مالکیت معنوی و ارتباط با سازنده",
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = Brush("#FDE68A")
            });

            Border bsalBadge = new Border
            {
                CornerRadius = new CornerRadius(5),
                Background = Brush("#26F59E0B"),
                Padding = new Thickness(6, 1, 6, 1)
            };
            bsalBadge.Child = new TextBlock
            {
                Text = "BSAL-1.0",
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = Brush("#FBBF24"),
                FlowDirection = FlowDirection.LeftToRight
            };
            Grid.SetColumn(bsalBadge, 1);
            licHeader.Children.Add(bsalBadge);
            licStack.Children.Add(licHeader);

            licStack.Children.Add(new TextBlock
            {
                Text = "این نرم‌افزار تحت مجوز رسمی استفاده غیرتجاری و الزام حفظ نام سازنده (BSAL-1.0) منتشر شده است. استفاده شخصی، آموزشی، پژوهشی و بشردوستانه کاملاً آزاد است؛ اما هرگونه بهره‌برداری تجاری، فروش، یا حذف و تغییر نام و لینک سازنده اصلی در نسخه‌های فورک‌شده یا مشتق‌شده اکیداً ممنوع است. برای ارسال پیشنهاد، ایده یا گزارش خطا از طریق تلگرام یا گیت‌هاب در تماس باشید.",
                FontSize = 10.3,
                Foreground = Brush("#E2E8F0"),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Justify,
                LineHeight = 16.5
            });

            licCard.Child = licStack;
            root.Children.Add(licCard);

            return root;
        }

        private static BitmapImage LoadCreatorPortrait()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream("TimeHover.creator.jpg"))
                {
                    if (s != null)
                    {
                        BitmapImage bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.StreamSource = s;
                        bmp.EndInit();
                        bmp.Freeze();
                        return bmp;
                    }
                }

                // Fallback to external creator.jpg beside exe
                string localPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "creator.jpg");
                if (File.Exists(localPath))
                {
                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(localPath, UriKind.Absolute);
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
            }
            catch { }
            return null;
        }

        private static Button CreateSocialButton(string text, string bgHex, string borderHex, string fgHex, string url)
        {
            Button btn = new Button
            {
                Content = text,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brush(fgHex),
                Background = Brush(bgHex),
                BorderBrush = Brush(borderHex),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 8, 10, 8),
                Cursor = Cursors.Hand
            };

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.OpacityProperty, 0.85, "bd"));
            tpl.Triggers.Add(hover);
            btn.Template = tpl;

            btn.Click += delegate
            {
                try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
                catch { }
            };
            return btn;
        }

        private static SolidColorBrush Brush(string hex)
        {
            SolidColorBrush b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
    }
}
