using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using CodeBase;
using HelianzBusiness;

namespace Helianz {
	///<summary>Modern, premium SaaS splash screen for Helianz Dental Practice Management.</summary>
	public partial class FormSplash : Form {
		private Timer _timerProgress;
		private float _progress = 0.15f;
		private string _statusText = "Memuat modul rekam medis, antrian & sinkronisasi...";

		///<summary>Launches the Helianz modern splash screen.</summary>
		public FormSplash() {
			InitializeComponent();
			DoubleBuffered = true;
			_timerProgress = new Timer();
			_timerProgress.Interval = 40;
			_timerProgress.Tick += (s, e) => {
				if (_progress < 0.92f) {
					_progress += 0.025f;
					if (_progress > 0.4f && _progress < 0.7f) {
						_statusText = "Menghubungkan layanan klinik & middle-tier...";
					} else if (_progress >= 0.7f) {
						_statusText = "Menyiapkan antarmuka pengguna...";
					}
					Invalidate();
				}
			};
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
			g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

			// 1. Deep Medical Navy/Slate Gradient Background
			using (LinearGradientBrush bgBrush = new LinearGradientBrush(
				new Point(0, 0),
				new Point(Width, Height),
				Color.FromArgb(15, 23, 42),    // #0F172A Deep Slate
				Color.FromArgb(24, 45, 85)))   // #182D55 Navy Slate
			{
				g.FillRectangle(bgBrush, 0, 0, Width, Height);
			}

			// 2. Glowing Top Accent Bar
			using (LinearGradientBrush accentBar = new LinearGradientBrush(
				new Point(0, 0),
				new Point(Width, 0),
				Color.FromArgb(2, 132, 199),   // Sky Blue
				Color.FromArgb(13, 148, 136)))  // Teal
			{
				g.FillRectangle(accentBar, 0, 0, Width, 4);
			}

			// 3. Subtle Outer Border
			using (Pen borderPen = new Pen(Color.FromArgb(40, 60, 100), 1f)) {
				g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
			}

			// 4. Logo & Dental Shield Emblem (Top Left / Center)
			int logoX = 42;
			int logoY = 48;
			int logoSize = 64;

			// Shield Background Glow
			Rectangle logoRect = new Rectangle(logoX, logoY, logoSize, logoSize);
			using (GraphicsPath shieldPath = new GraphicsPath()) {
				int r = 14;
				shieldPath.AddArc(logoRect.X, logoRect.Y, r * 2, r * 2, 180, 90);
				shieldPath.AddArc(logoRect.Right - r * 2, logoRect.Y, r * 2, r * 2, 270, 90);
				shieldPath.AddArc(logoRect.Right - r * 2, logoRect.Bottom - r * 2, r * 2, r * 2, 0, 90);
				shieldPath.AddArc(logoRect.X, logoRect.Bottom - r * 2, r * 2, r * 2, 90, 90);
				shieldPath.CloseFigure();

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

			// Medical Cross / Tooth Icon inside Shield
			using (SolidBrush whiteBrush = new SolidBrush(Color.White)) {
				int cx = logoX + logoSize / 2;
				int cy = logoY + logoSize / 2;
				int barW = 8;
				int barH = 28;
				g.FillRectangle(whiteBrush, cx - barW / 2, cy - barH / 2, barW, barH);
				g.FillRectangle(whiteBrush, cx - barH / 2, cy - barW / 2, barH, barW);
			}

			// 5. Brand Titles
			int textX = logoX + logoSize + 22;

			using (Font titleFont = new Font("Segoe UI", 24, FontStyle.Bold))
			using (SolidBrush textWhite = new SolidBrush(Color.White)) {
				g.DrawString("HELIANZ", titleFont, textWhite, textX, logoY - 4);
			}

			using (Font subtitleFont = new Font("Segoe UI", 9.5f, FontStyle.Bold))
			using (SolidBrush cyanText = new SolidBrush(Color.FromArgb(56, 189, 248))) {
				g.DrawString("DENTAL PRACTICE MANAGEMENT", subtitleFont, cyanText, textX + 2, logoY + 38);
			}

			// 6. SaaS Feature Badges / Pills
			string[] badges = { "Multi-Clinic", "Middle-Tier Net10", "Smart TV Queue" };
			int badgeX = 42;
			int badgeY = 145;
			using (Font badgeFont = new Font("Segoe UI", 8f, FontStyle.Bold))
			using (SolidBrush badgeBg = new SolidBrush(Color.FromArgb(30, 41, 65)))
			using (Pen badgePen = new Pen(Color.FromArgb(51, 65, 95), 1f))
			using (SolidBrush badgeText = new SolidBrush(Color.FromArgb(148, 163, 184))) {
				foreach (string badge in badges) {
					SizeF sz = g.MeasureString(badge, badgeFont);
					Rectangle bRect = new Rectangle(badgeX, badgeY, (int)sz.Width + 18, 24);
					using (GraphicsPath p = GraphicsHelper.GetRoundedPath(bRect, 6)) {
						g.FillPath(badgeBg, p);
						g.DrawPath(badgePen, p);
					}
					g.DrawString(badge, badgeFont, badgeText, badgeX + 9, badgeY + 4);
					badgeX += bRect.Width + 10;
				}
			}

			// 7. Status Text
			int progressY = 220;
			using (Font statusFont = new Font("Segoe UI", 8.5f, FontStyle.Regular))
			using (SolidBrush statusBrush = new SolidBrush(Color.FromArgb(148, 163, 184))) {
				g.DrawString(_statusText, statusFont, statusBrush, 42, progressY - 22);
			}

			// 8. Sleek Modern Progress Bar
			int barTrackX = 42;
			int barTrackW = Width - 84;
			int barTrackH = 6;
			Rectangle trackRect = new Rectangle(barTrackX, progressY, barTrackW, barTrackH);

			using (SolidBrush trackBrush = new SolidBrush(Color.FromArgb(30, 41, 59))) {
				using (GraphicsPath trackPath = GraphicsHelper.GetRoundedPath(trackRect, 3)) {
					g.FillPath(trackBrush, trackPath);
				}
			}

			int fillW = Math.Max(6, (int)(barTrackW * _progress));
			Rectangle fillRect = new Rectangle(barTrackX, progressY, fillW, barTrackH);

			using (LinearGradientBrush fillBrush = new LinearGradientBrush(
				new Point(barTrackX, 0),
				new Point(barTrackX + barTrackW, 0),
				Color.FromArgb(2, 132, 199),
				Color.FromArgb(6, 182, 212)))
			{
				using (GraphicsPath fillPath = GraphicsHelper.GetRoundedPath(fillRect, 3)) {
					g.FillPath(fillBrush, fillPath);
				}
			}

			// 9. Footer: Edition & Copyright
			using (Font footerFont = new Font("Segoe UI", 8f, FontStyle.Regular))
			using (SolidBrush footerBrush = new SolidBrush(Color.FromArgb(100, 116, 139))) {
				g.DrawString("Enterprise Commercial Edition", footerFont, footerBrush, 42, Height - 36);
				string copyright = "© 2026 PT Helianz Digital Medika";
				SizeF copySz = g.MeasureString(copyright, footerFont);
				g.DrawString(copyright, footerFont, footerBrush, Width - 42 - copySz.Width, Height - 36);
			}
		}

		protected override void OnFormClosing(FormClosingEventArgs e) {
			_timerProgress?.Stop();
			_timerProgress?.Dispose();
			base.OnFormClosing(e);
		}
	}
}