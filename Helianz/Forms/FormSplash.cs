using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using HelianzBusiness;

namespace Helianz {
	///<summary>Modern, premium SaaS splash screen with dental health thematic artwork for Helianz Dental Practice Management.</summary>
	public partial class FormSplash : Form {
		private Timer _timerProgress;
		private float _progress = 0.12f;
		private string _statusText = "Memuat modul rekam medis, odontogram & antrian...";
		private static Image _splashBgImage = null;
		private static Image _logoImage = null;
		private DateTime _showTime = DateTime.MinValue;
		private bool _isClosing = false;
		private const int MIN_DISPLAY_MS = 3200;

		///<summary>Launches the Helianz modern dental health splash screen.</summary>
		public FormSplash() {
			InitializeComponent();
			DoubleBuffered = true;
			LoadSplashImages();
			_timerProgress = new Timer();
			_timerProgress.Interval = 40;
			_timerProgress.Tick += (s, e) => {
				if (!_isClosing && _progress < 0.96f) {
					_progress += 0.012f;
					if (_progress > 0.30f && _progress < 0.60f) {
						_statusText = "Menghubungkan layanan klinik & database cloud...";
					} else if (_progress >= 0.60f && _progress < 0.85f) {
						_statusText = "Memverifikasi hak akses & sinkronisasi middle-tier...";
					} else if (_progress >= 0.85f) {
						_statusText = "Menyiapkan antarmuka pengguna Helianz...";
					}
					Invalidate();
				}
			};
		}

		public new void Show() {
			_showTime = DateTime.Now;
			base.Show();
			this.Refresh();
			Application.DoEvents();
		}

		public new void Show(IWin32Window owner) {
			_showTime = DateTime.Now;
			base.Show(owner);
			this.Refresh();
			Application.DoEvents();
		}

		public new void Close() {
			CloseSmooth();
		}

		public void CloseImmediate() {
			base.Close();
		}

		public void CloseSmooth() {
			if (_isClosing) return;
			_isClosing = true;
			_progress = 1.0f;
			_statusText = "Selesai! Membuka Helianz Dental...";
			this.Refresh();
			Application.DoEvents();

			int elapsed = (_showTime == DateTime.MinValue) ? MIN_DISPLAY_MS : (int)(DateTime.Now - _showTime).TotalMilliseconds;
			int remain = Math.Max(40, MIN_DISPLAY_MS - elapsed);

			Timer timerClose = new Timer();
			timerClose.Interval = remain;
			timerClose.Tick += (s, e) => {
				timerClose.Stop();
				timerClose.Dispose();
				try {
					base.Close();
					this.Dispose();
				} catch { }
			};
			timerClose.Start();
		}

		private static void LoadSplashImages() {
			if (_splashBgImage != null && _logoImage != null) return;
			try {
				Assembly asm = Assembly.GetExecutingAssembly();
				string[] names = asm.GetManifestResourceNames();
				foreach (string name in names) {
					if (_splashBgImage == null && name.EndsWith("dental_splash.jpg", StringComparison.OrdinalIgnoreCase)) {
						using (Stream stream = asm.GetManifestResourceStream(name)) {
							if (stream != null) {
								using (MemoryStream ms = new MemoryStream()) {
									stream.CopyTo(ms);
									_splashBgImage = Image.FromStream(ms);
								}
							}
						}
					}
					if (_logoImage == null && name.EndsWith("dental_logo.png", StringComparison.OrdinalIgnoreCase)) {
						using (Stream stream = asm.GetManifestResourceStream(name)) {
							if (stream != null) {
								using (MemoryStream ms = new MemoryStream()) {
									stream.CopyTo(ms);
									_logoImage = Image.FromStream(ms);
								}
							}
						}
					}
				}
			} catch { }

			if (_splashBgImage == null || _logoImage == null) {
				try {
					string[] searchDirs = new string[] {
						Application.StartupPath,
						Path.Combine(Application.StartupPath, "Resources"),
						AppDomain.CurrentDomain.BaseDirectory,
						Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources"),
						Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "Resources"),
						Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "Helianz", "Resources")
					};
					foreach (string dir in searchDirs) {
						if (_splashBgImage == null) {
							string p = Path.Combine(dir, "dental_splash.jpg");
							if (File.Exists(p)) _splashBgImage = Image.FromFile(p);
						}
						if (_logoImage == null) {
							string p = Path.Combine(dir, "dental_logo.png");
							if (File.Exists(p)) _logoImage = Image.FromFile(p);
						}
					}
				} catch { }
			}
		}

		///<summary>Allows updating progress and message from outside during startup.</summary>
		public void SetProgress(float progress, string status = "") {
			_progress = Math.Max(0f, Math.Min(1f, progress));
			if (!string.IsNullOrEmpty(status)) {
				_statusText = status;
			}
			Invalidate();
			Application.DoEvents();
		}

		private void FormSplash_Load(object sender, EventArgs e) {
			_timerProgress.Start();
			if (Plugins.PluginsAreLoaded) {
				Plugins.HookAddCode(this, "FormSplash.FormSplash_Load_end");
			}
		}

		protected override void OnPaint(PaintEventArgs e) {
			base.OnPaint(e);
			Graphics g = e.Graphics;
			g.SmoothingMode = SmoothingMode.HighQuality;
			g.InterpolationMode = InterpolationMode.HighQualityBicubic;
			g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

			// 1. Draw Dental Healthcare Thematic Background
			if (_splashBgImage != null) {
				g.DrawImage(_splashBgImage, 0, 0, Width, Height);

				// Dark navy vignette / gradient overlay to make text and controls pop
				using (LinearGradientBrush vignette = new LinearGradientBrush(
					new Point(0, 0),
					new Point(Width, Height),
					Color.FromArgb(210, 10, 18, 36),    // Dark Navy overlay
					Color.FromArgb(140, 15, 23, 42)))
				{
					g.FillRectangle(vignette, 0, 0, Width, Height);
				}
			}
			else {
				// Fallback Gradient
				using (LinearGradientBrush bgBrush = new LinearGradientBrush(
					new Point(0, 0),
					new Point(Width, Height),
					Color.FromArgb(15, 23, 42),
					Color.FromArgb(24, 45, 85)))
				{
					g.FillRectangle(bgBrush, 0, 0, Width, Height);
				}
			}

			// 2. Glowing Top Cyan Accent Bar
			using (LinearGradientBrush accentBar = new LinearGradientBrush(
				new Point(0, 0),
				new Point(Width, 0),
				Color.FromArgb(2, 132, 199),
				Color.FromArgb(13, 148, 136)))
			{
				g.FillRectangle(accentBar, 0, 0, Width, 3);
			}

			// 3. Subtle Modern Outer Border
			using (Pen borderPen = new Pen(Color.FromArgb(56, 189, 248), 1f)) {
				g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
			}

			// 4. Logo Emblem (Top Left)
			int logoX = 40;
			int logoY = 44;
			int logoSize = 64;

			if (_logoImage != null) {
				Rectangle rectLogo = new Rectangle(logoX, logoY, logoSize, logoSize);
				using (GraphicsPath pathLogo = GetRoundedRect(rectLogo, 14)) {
					g.SetClip(pathLogo);
					g.DrawImage(_logoImage, rectLogo);
					g.ResetClip();
					using (Pen p = new Pen(Color.FromArgb(56, 189, 248), 1.5f)) {
						g.DrawPath(p, pathLogo);
					}
				}
			}
			else {
				// Fallback Shield Emblem
				Rectangle logoRect = new Rectangle(logoX, logoY, logoSize, logoSize);
				using (GraphicsPath shieldPath = GetRoundedRect(logoRect, 14)) {
					using (LinearGradientBrush shieldBrush = new LinearGradientBrush(
						logoRect,
						Color.FromArgb(2, 132, 199),
						Color.FromArgb(14, 165, 233),
						LinearGradientMode.ForwardDiagonal))
					{
						g.FillPath(shieldBrush, shieldPath);
					}
					using (Pen shieldBorder = new Pen(Color.FromArgb(56, 189, 248), 1.5f)) {
						g.DrawPath(shieldBorder, shieldPath);
					}
				}
				using (SolidBrush whiteBrush = new SolidBrush(Color.White)) {
					int cx = logoX + logoSize / 2;
					int cy = logoY + logoSize / 2;
					int barW = 8;
					int barH = 26;
					g.FillRectangle(whiteBrush, cx - barW / 2, cy - barH / 2, barW, barH);
					g.FillRectangle(whiteBrush, cx - barH / 2, cy - barW / 2, barH, barW);
				}
			}

			// 5. Brand Typography
			int textX = logoX + logoSize + 18;

			using (Font titleFont = new Font("Segoe UI", 24, FontStyle.Bold))
			using (SolidBrush textWhite = new SolidBrush(Color.White)) {
				g.DrawString("HELIANZ", titleFont, textWhite, textX, logoY - 4);
			}

			using (Font subtitleFont = new Font("Segoe UI", 9.5f, FontStyle.Bold))
			using (SolidBrush cyanText = new SolidBrush(Color.FromArgb(56, 189, 248))) {
				g.DrawString("DENTAL PRACTICE MANAGEMENT", subtitleFont, cyanText, textX + 2, logoY + 38);
			}

			// 6. SaaS Feature Pills
			string[] badges = { "Multi-Clinic", "Middle-Tier Net10", "Smart TV Queue" };
			int badgeX = 40;
			int badgeY = 138;
			using (Font badgeFont = new Font("Segoe UI", 8f, FontStyle.Bold))
			using (SolidBrush badgeBg = new SolidBrush(Color.FromArgb(180, 15, 23, 42)))
			using (Pen badgeBorder = new Pen(Color.FromArgb(56, 189, 248), 1f))
			using (SolidBrush badgeText = new SolidBrush(Color.FromArgb(224, 242, 254))) {
				foreach (string badge in badges) {
					SizeF bSize = g.MeasureString(badge, badgeFont);
					Rectangle bRect = new Rectangle(badgeX, badgeY, (int)bSize.Width + 16, 24);
					using (GraphicsPath bPath = GetRoundedRect(bRect, 6)) {
						g.FillPath(badgeBg, bPath);
						g.DrawPath(badgeBorder, bPath);
						StringFormat sf = new StringFormat() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
						g.DrawString(badge, badgeFont, badgeText, bRect, sf);
					}
					badgeX += bRect.Width + 10;
				}
			}

			// 7. Status Text
			int progressX = 40;
			int progressY = 220;
			int progressWidth = Width - 80;
			int progressHeight = 6;

			using (Font statusFont = new Font("Segoe UI", 8.5f, FontStyle.Regular))
			using (SolidBrush statusBrush = new SolidBrush(Color.FromArgb(203, 213, 225))) {
				g.DrawString(_statusText, statusFont, statusBrush, progressX, progressY - 22);
			}

			// 8. Glowing Animated Progress Track & Bar
			Rectangle trackRect = new Rectangle(progressX, progressY, progressWidth, progressHeight);
			using (GraphicsPath trackPath = GetRoundedRect(trackRect, 3))
			using (SolidBrush trackBrush = new SolidBrush(Color.FromArgb(30, 41, 59))) {
				g.FillPath(trackBrush, trackPath);
			}

			int currentBarWidth = Math.Max(6, (int)(progressWidth * _progress));
			Rectangle barRect = new Rectangle(progressX, progressY, currentBarWidth, progressHeight);
			using (GraphicsPath barPath = GetRoundedRect(barRect, 3))
			using (LinearGradientBrush barBrush = new LinearGradientBrush(
				barRect,
				Color.FromArgb(2, 132, 199),    // Sky 600
				Color.FromArgb(56, 189, 248),   // Sky 400
				LinearGradientMode.Horizontal))
			{
				g.FillPath(barBrush, barPath);
			}

			// 9. Footer Info
			using (Font footerFont = new Font("Segoe UI", 7.5f, FontStyle.Regular))
			using (SolidBrush footerBrush = new SolidBrush(Color.FromArgb(148, 163, 184))) {
				g.DrawString("Enterprise Commercial Edition", footerFont, footerBrush, progressX, Height - 30);
				string copyright = "© 2026 PT Helianz Digital Medika";
				SizeF copySize = g.MeasureString(copyright, footerFont);
				g.DrawString(copyright, footerFont, footerBrush, Width - progressX - copySize.Width, Height - 30);
			}
		}

		private static GraphicsPath GetRoundedRect(Rectangle bounds, int radius) {
			GraphicsPath path = new GraphicsPath();
			int diameter = radius * 2;
			if (diameter > bounds.Width) diameter = bounds.Width;
			if (diameter > bounds.Height) diameter = bounds.Height;
			Rectangle arc = new Rectangle(bounds.Location, new Size(diameter, diameter));

			path.AddArc(arc, 180, 90);
			arc.X = bounds.Right - diameter;
			path.AddArc(arc, 270, 90);
			arc.Y = bounds.Bottom - diameter;
			path.AddArc(arc, 0, 90);
			arc.X = bounds.Left;
			path.AddArc(arc, 90, 90);
			path.CloseFigure();
			return path;
		}
	}
}