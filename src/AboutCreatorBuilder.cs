using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace TimeHover
{
    public static class AboutCreatorBuilder
    {
        public const string TelegramUrl = "https://t.me/Ham3d_Note";
        public const string GitHubUrl = "https://github.com/Ham3d-s";
        public const string LandingUrl = "https://ham3d-s.github.io/TimeHover/";

        public static StackPanel BuildAboutPanel()
        {
            StackPanel root = new StackPanel();

            // 1. Hero Creator Banner Card (Emerald-to-Cyan subtle glass gradient)
            LinearGradientBrush heroBg = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            heroBg.GradientStops.Add(new GradientStop(Color.FromArgb(46, 16, 185, 129), 0.0));
            heroBg.GradientStops.Add(new GradientStop(Color.FromArgb(24, 56, 189, 248), 0.55));
            heroBg.GradientStops.Add(new GradientStop(Color.FromArgb(20, 15, 23, 42), 1.0));

            Border profileCard = new Border
            {
                CornerRadius = new CornerRadius(16),
                Background = heroBg,
                BorderBrush = Brush("#4434D399"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 14, 14, 13),
                Margin = new Thickness(0, 0, 0, 11)
            };

            StackPanel profileStack = new StackPanel();

            // Top micro bar: Brand + Version & Release Date pill
            Grid topMeta = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            topMeta.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topMeta.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            topMeta.Children.Add(new TextBlock
            {
                Text = "⏱️ TimeHover • دستیار شیشه‌ای دسکتاپ",
                FontSize = 11.4,
                FontWeight = FontWeights.Bold,
                Foreground = Brush("#6EE7B7"),
                VerticalAlignment = VerticalAlignment.Center
            });

            Border verBadge = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = Brush("#2A10B981"),
                BorderBrush = Brush("#6634D399"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 2.5, 8, 2.5),
                VerticalAlignment = VerticalAlignment.Center
            };
            verBadge.Child = new TextBlock
            {
                Text = AppVersion.Tag + "  •  " + AppVersion.ReleaseDate,
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = Brush("#A7F3D0"),
                FlowDirection = FlowDirection.LeftToRight
            };
            Grid.SetColumn(verBadge, 1);
            topMeta.Children.Add(verBadge);
            profileStack.Children.Add(topMeta);

            // Creator identity row
            Grid topProfile = new Grid();
            topProfile.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topProfile.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Grid avatarHost = new Grid
            {
                Width = 76,
                Height = 84,
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Top
            };

            Border avatarFrame = new Border
            {
                Width = 74,
                Height = 74,
                CornerRadius = new CornerRadius(16),
                BorderBrush = Brush("#34D399"),
                BorderThickness = new Thickness(1.8),
                Background = Brush("#0B0F19"),
                VerticalAlignment = VerticalAlignment.Top,
                ClipToBounds = true
            };
            avatarFrame.Effect = new DropShadowEffect
            {
                Color = Color.FromRgb(16, 185, 129),
                BlurRadius = 12,
                ShadowDepth = 0,
                Opacity = 0.35
            };

            BitmapImage portrait = LoadCreatorPortrait();
            if (portrait != null)
            {
                avatarFrame.Child = new Image { Source = portrait, Stretch = Stretch.UniformToFill };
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
                Background = Brush("#F0064E3B"),
                BorderBrush = Brush("#34D399"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(7, 1.5, 7, 1.5),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom
            };
            archBadge.Child = new TextBlock
            {
                Text = "ARCHITECT",
                FontSize = 7.8,
                FontWeight = FontWeights.Bold,
                Foreground = Brush("#6EE7B7"),
                FlowDirection = FlowDirection.LeftToRight
            };
            avatarHost.Children.Add(archBadge);

            Grid.SetColumn(avatarHost, 0);
            topProfile.Children.Add(avatarHost);

            StackPanel infoStack = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
            infoStack.Children.Add(new TextBlock
            {
                Text = "حامد صالحی (Hamed Salehi)",
                FontSize = 13.4,
                FontWeight = FontWeights.Bold,
                Foreground = Brush("#FFFFFF")
            });

            Border roleBadge = new Border
            {
                CornerRadius = new CornerRadius(6),
                Background = Brush("#26F59E0B"),
                BorderBrush = Brush("#55F59E0B"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(7, 2, 7, 2),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 4, 0, 6)
            };
            roleBadge.Child = new TextBlock
            {
                Text = "Creator & Security Researcher",
                FontSize = 9.4,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brush("#FBBF24"),
                FlowDirection = FlowDirection.LeftToRight
            };
            infoStack.Children.Add(roleBadge);

            infoStack.Children.Add(new TextBlock
            {
                Text = "طراح و توسعه‌دهنده TimeHover؛ ساخته‌شده با تمرکز بر سرعت بومی، زیبایی شیشه‌ای، خودترمیمی و حریم خصوصی کامل بدون وابستگی خارجی.",
                FontSize = 10.4,
                Foreground = Brush("#CBD5E1"),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Justify,
                LineHeight = 16.8
            });

            Grid.SetColumn(infoStack, 1);
            topProfile.Children.Add(infoStack);
            profileStack.Children.Add(topProfile);

            // 3 Interactive Social / Web Pills
            Grid linkBtns = new Grid { Margin = new Thickness(0, 11, 0, 0) };
            linkBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            linkBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            linkBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            linkBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            linkBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Button tgBtn = CreateSocialButton("تلگرام", "#182F44", "#4438BDF8", "#7DD3FC", TelegramUrl);
            Grid.SetColumn(tgBtn, 0);
            linkBtns.Children.Add(tgBtn);

            Button ghBtn = CreateSocialButton("گیت‌هاب", "#181E2B", "#3AFFFFFF", "#F1F5F9", GitHubUrl);
            Grid.SetColumn(ghBtn, 2);
            linkBtns.Children.Add(ghBtn);

            Button webBtn = CreateSocialButton("وب‌سایت", "#12342C", "#4410B981", "#6EE7B7", LandingUrl);
            Grid.SetColumn(webBtn, 4);
            linkBtns.Children.Add(webBtn);

            profileStack.Children.Add(linkBtns);
            profileCard.Child = profileStack;
            root.Children.Add(profileCard);

            // 2. What's New Spotlight Mini-Cards
            Border newsCard = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = Brush("#1238BDF8"),
                BorderBrush = Brush("#3638BDF8"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 11, 12, 10),
                Margin = new Thickness(0, 0, 0, 11)
            };
            StackPanel newsStack = new StackPanel();
            newsStack.Children.Add(new TextBlock
            {
                Text = "✨ تازه‌های درخشان نسخه " + AppVersion.Tag,
                FontSize = 11.6,
                FontWeight = FontWeights.Bold,
                Foreground = Brush("#7DD3FC"),
                Margin = new Thickness(0, 0, 0, 8)
            });

            for (int i = 0; i < AppVersion.LatestUpdateHighlights.Length; i++)
            {
                string raw = AppVersion.LatestUpdateHighlights[i] ?? string.Empty;
                string[] parts = raw.Split('|');
                string glyph = (parts.Length >= 3) ? parts[0] : "✦";
                string title = (parts.Length >= 3) ? parts[1] : "به‌روزرسانی";
                string desc = (parts.Length >= 3) ? parts[2] : raw;

                Border itemCard = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Background = Brush("#120F172A"),
                    BorderBrush = Brush("#1EFFFFFF"),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(9, 7, 9, 7),
                    Margin = new Thickness(0, 0, 0, (i == AppVersion.LatestUpdateHighlights.Length - 1) ? 0 : 6)
                };
                Grid row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                Border iconBox = new Border
                {
                    Width = 26,
                    Height = 26,
                    CornerRadius = new CornerRadius(8),
                    Background = Brush("#2238BDF8"),
                    Margin = new Thickness(0, 1, 8, 0),
                    VerticalAlignment = VerticalAlignment.Top,
                    Child = new TextBlock
                    {
                        Text = glyph,
                        FontSize = 12.5,
                        Foreground = Brush("#7DD3FC"),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                Grid.SetColumn(iconBox, 0);
                row.Children.Add(iconBox);

                StackPanel txtStack = new StackPanel();
                txtStack.Children.Add(new TextBlock
                {
                    Text = title,
                    FontSize = 10.6,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brush("#F8FAFC")
                });
                txtStack.Children.Add(new TextBlock
                {
                    Text = desc,
                    FontSize = 9.8,
                    Foreground = Brush("#CBD5E1"),
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 15.5,
                    Margin = new Thickness(0, 2, 0, 0)
                });
                Grid.SetColumn(txtStack, 1);
                row.Children.Add(txtStack);

                itemCard.Child = row;
                newsStack.Children.Add(itemCard);
            }
            newsCard.Child = newsStack;
            root.Children.Add(newsCard);

            // 3. Key Capabilities 2-Column Compact Grid
            Border featCard = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = Brush("#10FFFFFF"),
                BorderBrush = Brush("#1EFFFFFF"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 11, 12, 10),
                Margin = new Thickness(0, 0, 0, 11)
            };
            StackPanel featStack = new StackPanel();
            featStack.Children.Add(new TextBlock
            {
                Text = "امکانات کلیدی TimeHover",
                FontSize = 11.6,
                FontWeight = FontWeights.Bold,
                Foreground = Brush("#34D399"),
                Margin = new Thickness(0, 0, 0, 8)
            });

            string[,] caps = new string[,]
            {
                { "📅", "تقویم سه‌گانه time.ir", "شمسی، قمری و میلادی بدون گرفتن فوکوس" },
                { "⧉", "پرتال زنده DWM", "برش ۶۰fps پنجره‌ها + حالت شبح و اسنپ" },
                { "⚡", "کرم‌چاله WebSocket و تمام‌صفحه", "ترک‌پد ۶۰Hz، چندمانیتوره افقی/عمودی و تونل هوشمند" },
                { "⌨", "نجات کیبورد (Alt+Q)", "اصلاح مستقیم فارسی ⇄ انگلیسی در هر کادر" },
                { "📈", "بازار چنددارایی زنده", "۴۵+ ارز و رمزارز با نمودار زنده بدون API" },
                { "🔌", "برق من ۴ لایه", "اتصال تک‌کلیک، هشدار صوتی و هایبرنت امن" },
                { "🔍", "لنز کلیپ‌بورد هوشمند", "تبدیل فوری ارز، تاریخ، تایم‌زون و Unix" },
                { "📡", "رادار v2rayN و تله‌متری", "سنجش پینگ داخلی/تونل + حلقه رنگی AQI" }
            };

            Grid capGrid = new Grid();
            capGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            capGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(7) });
            capGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            int rows = (caps.GetLength(0) + 1) / 2;
            for (int r = 0; r < rows; r++) capGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            for (int i = 0; i < caps.GetLength(0); i++)
            {
                int r = i / 2;
                int c = (i % 2 == 0) ? 0 : 2;
                Border cell = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Background = Brush("#10FFFFFF"),
                    BorderBrush = Brush("#18FFFFFF"),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(8, 7, 8, 7),
                    Margin = new Thickness(0, 0, 0, (r == rows - 1) ? 0 : 7)
                };
                StackPanel cs = new StackPanel();
                cs.Children.Add(new TextBlock
                {
                    Text = caps[i, 0] + " " + caps[i, 1],
                    FontSize = 10.2,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Brush("#F1F5F9")
                });
                cs.Children.Add(new TextBlock
                {
                    Text = caps[i, 2],
                    FontSize = 9.2,
                    Foreground = Brush("#94A3B8"),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 0, 0)
                });
                cell.Child = cs;
                Grid.SetRow(cell, r);
                Grid.SetColumn(cell, c);
                capGrid.Children.Add(cell);
            }

            featStack.Children.Add(capGrid);
            featCard.Child = featStack;
            root.Children.Add(featCard);

            // 3.5 Architecture & Privacy Telemetry Strip
            Border archStrip = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = Brush("#1210B981"),
                BorderBrush = Brush("#3310B981"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 0, 0, 11)
            };
            archStrip.Child = new TextBlock
            {
                Text = "🛡️ حریم خصوصی و معماری v2.0: فایل تک‌اجرایی بدون وابستگی • ذخیره محلی با رمزنگاری DPAPI • صفر تله‌متری • پاکت یک‌بارخوان فقط در RAM",
                FontSize = 9.4,
                FontWeight = FontWeights.Medium,
                Foreground = Brush("#A7F3D0"),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                LineHeight = 15
            };
            root.Children.Add(archStrip);

            // 4. BSAL-1.0 License Card
            Border licCard = new Border
            {
                CornerRadius = new CornerRadius(13),
                Background = Brush("#14F59E0B"),
                BorderBrush = Brush("#3AF59E0B"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10, 12, 10)
            };
            StackPanel licStack = new StackPanel();
            licStack.Children.Add(new TextBlock
            {
                Text = "⚖️ مجوز انتشار: BSAL-1.0 (غیرتجاری با الزام حفظ نام سازنده)",
                FontSize = 10.6,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brush("#FBBF24"),
                Margin = new Thickness(0, 0, 0, 4)
            });
            licStack.Children.Add(new TextBlock
            {
                Text = "استفاده شخصی، آموزشی، پژوهشی و بشردوستانه کاملاً آزاد است. هرگونه استفاده تجاری، فروش یا حذف و تغییر نام و لینک سازنده اصلی در نسخه‌های ویرایش‌شده ممنوع است.",
                FontSize = 10,
                Foreground = Brush("#E2E8F0"),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Justify,
                LineHeight = 16
            });
            licCard.Child = licStack;
            root.Children.Add(licCard);

            return root;
        }

        private static Button CreateSocialButton(string text, string bgHex, string borderHex, string fgHex, string url)
        {
            Button btn = new Button
            {
                Content = text,
                FontSize = 10.8,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brush(fgHex),
                Background = Brush(bgHex),
                BorderBrush = Brush(borderHex),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 6.5, 8, 6.5),
                Cursor = Cursors.Hand
            };

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            bd.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = RelativeSource.TemplatedParent });
            bd.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { RelativeSource = RelativeSource.TemplatedParent });
            bd.SetBinding(Border.BorderThicknessProperty, new Binding("BorderThickness") { RelativeSource = RelativeSource.TemplatedParent });
            bd.SetBinding(Border.PaddingProperty, new Binding("Padding") { RelativeSource = RelativeSource.TemplatedParent });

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

        private static BitmapImage LoadCreatorPortrait()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream stream = asm.GetManifestResourceStream("TimeHover.creator.jpg"))
                {
                    if (stream == null) return null;
                    BitmapImage img = new BitmapImage();
                    img.BeginInit();
                    img.CacheOption = BitmapCacheOption.OnLoad;
                    img.StreamSource = stream;
                    img.EndInit();
                    img.Freeze();
                    return img;
                }
            }
            catch { return null; }
        }

        private static SolidColorBrush Brush(string hex)
        {
            SolidColorBrush b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
    }
}
