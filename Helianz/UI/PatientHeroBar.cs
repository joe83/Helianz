using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using CodeBase;
using HelianzBusiness;

namespace Helianz.UI {
	///<summary>Modern SaaS Patient Context Hero Header. Displays high-fidelity patient demographics, avatar initials,
	///medical alerts, balance pill, and quick communication actions (WhatsApp / Phone).</summary>
	[DefaultEvent("SelectPatientClicked")]
	public class PatientHeroBar : Control {
		#region Fields
		private Patient _patient;
		public LayoutManagerForms LayoutManager = new LayoutManagerForms();
		private Rectangle _rectAvatar;
		private Rectangle _rectBtnSelect;
		private Rectangle _rectBtnWhatsApp;
		private Rectangle _rectBtnPhone;
		private Rectangle _rectPillBalance;
		private Rectangle _rectPillAlert;
		private bool _isHoverSelect;
		private bool _isHoverWhatsApp;
		private bool _isHoverPhone;
		private ToolTip _toolTip;
		#endregion Fields

		#region Events
		public event EventHandler SelectPatientClicked;
		public event EventHandler WhatsAppClicked;
		#endregion Events

		#region Constructor
		public PatientHeroBar() {
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.DoubleBuffer | ControlStyles.ResizeRedraw, true);
			DoubleBuffered = true;
			Height = 46;
			Dock = DockStyle.Top;
			Font = new Font("Segoe UI", 9f);
			_toolTip = new ToolTip();
			_toolTip.InitialDelay = 400;
			Cursor = Cursors.Default;
		}
		#endregion Constructor

		#region Properties
		[Browsable(false)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public Patient CurrentPatient {
			get => _patient;
			set {
				_patient = value;
				Invalidate();
			}
		}
		#endregion Properties

		#region Public Methods
		public void SetPatient(Patient patient) {
			_patient = patient;
			Invalidate();
		}
		#endregion Public Methods

		#region Mouse & Interaction
		protected override void OnMouseMove(MouseEventArgs e) {
			base.OnMouseMove(e);
			bool prevHoverSelect = _isHoverSelect;
			bool prevHoverWA = _isHoverWhatsApp;
			bool prevHoverPhone = _isHoverPhone;

			_isHoverSelect = _rectBtnSelect.Contains(e.Location) || _rectAvatar.Contains(e.Location);
			_isHoverWhatsApp = !_rectBtnWhatsApp.IsEmpty && _rectBtnWhatsApp.Contains(e.Location);
			_isHoverPhone = !_rectBtnPhone.IsEmpty && _rectBtnPhone.Contains(e.Location);

			if(_isHoverSelect != prevHoverSelect || _isHoverWhatsApp != prevHoverWA || _isHoverPhone != prevHoverPhone) {
				Invalidate();
			}

			if(_isHoverWhatsApp) {
				Cursor = Cursors.Hand;
				_toolTip.SetToolTip(this, "Click to open WhatsApp chat with patient");
			}
			else if(_isHoverPhone) {
				Cursor = Cursors.Hand;
				_toolTip.SetToolTip(this, "Click to copy phone number to clipboard");
			}
			else if(_isHoverSelect) {
				Cursor = Cursors.Hand;
				_toolTip.SetToolTip(this, _patient == null || _patient.PatNum == 0 ? "Click to search and select a patient" : "Click to change selected patient");
			}
			else if(!_rectPillAlert.IsEmpty && _rectPillAlert.Contains(e.Location)) {
				Cursor = Cursors.Default;
				_toolTip.SetToolTip(this, _patient?.MedUrgNote != "" ? $"Medical Alert: {_patient?.MedUrgNote}" : "Pre-medication required");
			}
			else {
				Cursor = Cursors.Default;
				_toolTip.SetToolTip(this, "");
			}
		}

		protected override void OnMouseLeave(EventArgs e) {
			base.OnMouseLeave(e);
			_isHoverSelect = false;
			_isHoverWhatsApp = false;
			_isHoverPhone = false;
			Invalidate();
		}

		protected override void OnMouseClick(MouseEventArgs e) {
			base.OnMouseClick(e);
			if(e.Button != MouseButtons.Left) {
				return;
			}
			if(_rectBtnSelect.Contains(e.Location) || _rectAvatar.Contains(e.Location)) {
				SelectPatientClicked?.Invoke(this, EventArgs.Empty);
			}
			else if(!_rectBtnWhatsApp.IsEmpty && _rectBtnWhatsApp.Contains(e.Location)) {
				LaunchWhatsApp();
			}
			else if(!_rectBtnPhone.IsEmpty && _rectBtnPhone.Contains(e.Location)) {
				CopyPhoneToClipboard();
			}
		}

		private void LaunchWhatsApp() {
			if(_patient == null) {
				return;
			}
			string phone = !string.IsNullOrWhiteSpace(_patient.WirelessPhone) ? _patient.WirelessPhone : _patient.HmPhone;
			if(string.IsNullOrWhiteSpace(phone)) {
				MsgBox.Show(this, "No mobile phone number recorded for this patient.");
				return;
			}
			string cleanPhone = new string(Array.FindAll(phone.ToCharArray(), char.IsDigit));
			if(cleanPhone.StartsWith("0")) {
				cleanPhone = "62" + cleanPhone.Substring(1); // Default Indonesia country code
			}
			try {
				System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo($"https://wa.me/{cleanPhone}") { UseShellExecute = true });
			}
			catch(Exception ex) {
				MessageBox.Show($"Unable to open WhatsApp: {ex.Message}");
			}
			WhatsAppClicked?.Invoke(this, EventArgs.Empty);
		}

		private void CopyPhoneToClipboard() {
			if(_patient == null) {
				return;
			}
			string phone = !string.IsNullOrWhiteSpace(_patient.WirelessPhone) ? _patient.WirelessPhone : _patient.HmPhone;
			if(!string.IsNullOrWhiteSpace(phone)) {
				try {
					Clipboard.SetText(phone);
					_toolTip.Show("Phone copied to clipboard!", this, _rectBtnPhone.Right, _rectBtnPhone.Bottom, 1500);
				}
				catch {
					// Clipboard access swallowed
				}
			}
		}
		#endregion Mouse & Interaction

		#region Painting
		protected override void OnPaint(PaintEventArgs e) {
			Graphics g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

			// Background gradient (Clean SaaS Slate/White)
			using(LinearGradientBrush brushBack = new LinearGradientBrush(ClientRectangle, Color.FromArgb(255, 255, 255), Color.FromArgb(248, 250, 252), LinearGradientMode.Vertical)) {
				g.FillRectangle(brushBack, ClientRectangle);
			}

			// Bottom border line (#E2E8F0)
			using(Pen penBorder = new Pen(Color.FromArgb(226, 232, 240), 1)) {
				g.DrawLine(penBorder, 0, Height - 1, Width, Height - 1);
			}

			if(_patient == null || _patient.PatNum == 0) {
				DrawEmptyState(g);
			}
			else {
				DrawPatientContext(g);
			}
		}

		private void DrawEmptyState(Graphics g) {
			_rectBtnWhatsApp = Rectangle.Empty;
			_rectBtnPhone = Rectangle.Empty;
			_rectPillAlert = Rectangle.Empty;
			_rectPillBalance = Rectangle.Empty;

			int pad = LayoutManager.Scale(10);
			int avatarSize = LayoutManager.Scale(32);
			int avatarY = (Height - avatarSize) / 2;
			_rectAvatar = new Rectangle(pad, avatarY, avatarSize, avatarSize);

			// Placeholder Avatar Circle (#E2E8F0)
			using(SolidBrush brushAvatar = new SolidBrush(Color.FromArgb(241, 245, 249)))
			using(Pen penAvatar = new Pen(Color.FromArgb(203, 213, 225), 1)) {
				g.FillEllipse(brushAvatar, _rectAvatar);
				g.DrawEllipse(penAvatar, _rectAvatar);
			}

			using(Font fontIcon = new Font("Segoe UI", 11f, FontStyle.Regular))
			using(SolidBrush brushIcon = new SolidBrush(Color.FromArgb(148, 163, 184))) {
				StringFormat sf = new StringFormat() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
				g.DrawString("👤", fontIcon, brushIcon, _rectAvatar, sf);
			}

			// Empty prompt text
			int textX = _rectAvatar.Right + LayoutManager.Scale(10);
			using(Font fontMain = new Font("Segoe UI", 9.5f, FontStyle.Bold))
			using(Font fontSub = new Font("Segoe UI", 8.25f, FontStyle.Regular))
			using(SolidBrush brushMain = new SolidBrush(Color.FromArgb(71, 85, 105)))
			using(SolidBrush brushSub = new SolidBrush(Color.FromArgb(148, 163, 184))) {
				g.DrawString("No patient selected", fontMain, brushMain, textX, LayoutManager.Scale(7));
				g.DrawString("Select or search a patient to view chart, demographics, and clinical history", fontSub, brushSub, textX, LayoutManager.Scale(23));
			}

			// "Select Patient" Action Button on right
			int btnWidth = LayoutManager.Scale(120);
			int btnHeight = LayoutManager.Scale(28);
			int btnX = Width - btnWidth - LayoutManager.Scale(14);
			int btnY = (Height - btnHeight) / 2;
			_rectBtnSelect = new Rectangle(btnX, btnY, btnWidth, btnHeight);

			DrawPillButton(g, _rectBtnSelect, "🔍 Select Patient", Color.FromArgb(37, 99, 235), Color.White, _isHoverSelect, true);
		}

		private void DrawPatientContext(Graphics g) {
			int pad = LayoutManager.Scale(8);
			int avatarSize = LayoutManager.Scale(32);
			int avatarY = (Height - avatarSize) / 2;
			_rectAvatar = new Rectangle(pad, avatarY, avatarSize, avatarSize);

			// 1. Avatar Circle with Initials
			string initials = GetInitials(_patient);
			Color avatarColor1 = _patient.Gender == PatientGender.Female ? Color.FromArgb(219, 39, 119) : Color.FromArgb(37, 99, 235);
			Color avatarColor2 = _patient.Gender == PatientGender.Female ? Color.FromArgb(157, 23, 77) : Color.FromArgb(29, 78, 216);

			using(LinearGradientBrush brushAvatar = new LinearGradientBrush(_rectAvatar, avatarColor1, avatarColor2, LinearGradientMode.ForwardDiagonal)) {
				g.FillEllipse(brushAvatar, _rectAvatar);
			}
			using(Pen penAvatar = new Pen(Color.FromArgb(255, 255, 255, 180), 1)) {
				g.DrawEllipse(penAvatar, _rectAvatar);
			}

			using(Font fontInitials = new Font("Segoe UI", 9.5f, FontStyle.Bold))
			using(SolidBrush brushInitials = new SolidBrush(Color.White)) {
				StringFormat sf = new StringFormat() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
				g.DrawString(initials, fontInitials, brushInitials, _rectAvatar, sf);
			}

			// 2. Patient Demographics & ID
			int curX = _rectAvatar.Right + LayoutManager.Scale(10);
			string nameLF = _patient.GetNameLF();
			if(string.IsNullOrWhiteSpace(nameLF)) {
				nameLF = $"Patient #{_patient.PatNum}";
			}

			using(Font fontName = new Font("Segoe UI", 10.5f, FontStyle.Bold))
			using(SolidBrush brushName = new SolidBrush(Color.FromArgb(15, 23, 42))) {
				SizeF sizeName = g.MeasureString(nameLF, fontName);
				g.DrawString(nameLF, fontName, brushName, curX, LayoutManager.Scale(5));

				// PatNum badge pill
				int idBadgeX = curX + (int)sizeName.Width + LayoutManager.Scale(6);
				string idText = $"#{_patient.PatNum}";
				using(Font fontId = new Font("Segoe UI", 7.75f, FontStyle.Bold)) {
					SizeF sizeId = g.MeasureString(idText, fontId);
					Rectangle rectId = new Rectangle(idBadgeX, LayoutManager.Scale(7), (int)sizeId.Width + LayoutManager.Scale(8), LayoutManager.Scale(16));
					DrawBadgePill(g, rectId, idText, fontId, Color.FromArgb(239, 246, 255), Color.FromArgb(30, 64, 175), Color.FromArgb(191, 219, 254));
				}
			}

			// Subtitle line: Age, DOB, Gender
			string ageStr = Patients.AgeToString(Patients.DateToAge(_patient.Birthdate));
			string dobStr = _patient.Birthdate.Year > 1880 ? _patient.Birthdate.ToString("dd-MMM-yyyy") : "";
			string genderStr = _patient.Gender == PatientGender.Male ? "♂ Male" : (_patient.Gender == PatientGender.Female ? "♀ Female" : "");
			string demoText = $"{ageStr}{(dobStr != "" ? $" ({dobStr})" : "")}{(genderStr != "" ? $" • {genderStr}" : "")}";

			using(Font fontSub = new Font("Segoe UI", 8.25f, FontStyle.Regular))
			using(SolidBrush brushSub = new SolidBrush(Color.FromArgb(100, 116, 139))) {
				g.DrawString(demoText, fontSub, brushSub, curX, LayoutManager.Scale(24));
			}

			// 3. Middle Section: Badges (Phone, Medical Alert, Balance)
			int badgeStartX = curX + LayoutManager.Scale(230);
			if(badgeStartX < Width / 2) {
				badgeStartX = Width / 2 - LayoutManager.Scale(60);
			}

			int badgeY = (Height - LayoutManager.Scale(22)) / 2;

			// Phone Badge
			string phone = !string.IsNullOrWhiteSpace(_patient.WirelessPhone) ? _patient.WirelessPhone : _patient.HmPhone;
			if(!string.IsNullOrWhiteSpace(phone)) {
				string phoneLabel = $"📞 {phone}";
				using(Font fontPhone = new Font("Segoe UI", 8f, FontStyle.Regular)) {
					SizeF sizePhone = g.MeasureString(phoneLabel, fontPhone);
					_rectBtnPhone = new Rectangle(badgeStartX, badgeY, (int)sizePhone.Width + LayoutManager.Scale(10), LayoutManager.Scale(22));
					Color bgPhone = _isHoverPhone ? Color.FromArgb(226, 232, 240) : Color.FromArgb(241, 245, 249);
					DrawBadgePill(g, _rectBtnPhone, phoneLabel, fontPhone, bgPhone, Color.FromArgb(51, 65, 85), Color.FromArgb(203, 213, 225));
					badgeStartX = _rectBtnPhone.Right + LayoutManager.Scale(6);
				}
			}
			else {
				_rectBtnPhone = Rectangle.Empty;
			}

			// WhatsApp Action Badge
			if(!string.IsNullOrWhiteSpace(phone)) {
				string waLabel = "💬 WhatsApp";
				using(Font fontWA = new Font("Segoe UI", 8f, FontStyle.Bold)) {
					SizeF sizeWA = g.MeasureString(waLabel, fontWA);
					_rectBtnWhatsApp = new Rectangle(badgeStartX, badgeY, (int)sizeWA.Width + LayoutManager.Scale(12), LayoutManager.Scale(22));
					Color bgWA = _isHoverWhatsApp ? Color.FromArgb(187, 247, 208) : Color.FromArgb(220, 252, 231);
					DrawBadgePill(g, _rectBtnWhatsApp, waLabel, fontWA, bgWA, Color.FromArgb(22, 101, 52), Color.FromArgb(134, 239, 172));
					badgeStartX = _rectBtnWhatsApp.Right + LayoutManager.Scale(6);
				}
			}
			else {
				_rectBtnWhatsApp = Rectangle.Empty;
			}

			// Medical Alert Badge
			bool hasAlert = !string.IsNullOrWhiteSpace(_patient.MedUrgNote) || _patient.Premed;
			if(hasAlert) {
				string alertText = "⚠️ " + (!string.IsNullOrWhiteSpace(_patient.MedUrgNote) ? _patient.MedUrgNote : "Pre-Med Req");
				if(alertText.Length > 24) {
					alertText = alertText.Substring(0, 21) + "...";
				}
				using(Font fontAlert = new Font("Segoe UI", 8f, FontStyle.Bold)) {
					SizeF sizeAlert = g.MeasureString(alertText, fontAlert);
					_rectPillAlert = new Rectangle(badgeStartX, badgeY, (int)sizeAlert.Width + LayoutManager.Scale(10), LayoutManager.Scale(22));
					DrawBadgePill(g, _rectPillAlert, alertText, fontAlert, Color.FromArgb(255, 228, 230), Color.FromArgb(159, 18, 57), Color.FromArgb(253, 164, 175));
					badgeStartX = _rectPillAlert.Right + LayoutManager.Scale(6);
				}
			}
			else {
				_rectPillAlert = Rectangle.Empty;
			}

			// Financial Balance Badge
			double bal = _patient.BalTotal;
			string balText = bal <= 0 ? "$0.00 Bal" : $"{bal.ToString("c")} Due";
			Color balBg = bal <= 0 ? Color.FromArgb(240, 253, 244) : Color.FromArgb(254, 242, 242);
			Color balTextCol = bal <= 0 ? Color.FromArgb(22, 101, 52) : Color.FromArgb(185, 28, 28);
			Color balBorder = bal <= 0 ? Color.FromArgb(187, 247, 208) : Color.FromArgb(254, 202, 202);

			using(Font fontBal = new Font("Segoe UI", 8f, FontStyle.Bold)) {
				SizeF sizeBal = g.MeasureString(balText, fontBal);
				_rectPillBalance = new Rectangle(badgeStartX, badgeY, (int)sizeBal.Width + LayoutManager.Scale(10), LayoutManager.Scale(22));
				DrawBadgePill(g, _rectPillBalance, balText, fontBal, balBg, balTextCol, balBorder);
			}

			// 4. Right Action: "Change Patient" button
			int btnWidth = LayoutManager.Scale(110);
			int btnHeight = LayoutManager.Scale(26);
			int btnX = Width - btnWidth - LayoutManager.Scale(12);
			int btnY = (Height - btnHeight) / 2;
			_rectBtnSelect = new Rectangle(btnX, btnY, btnWidth, btnHeight);

			DrawPillButton(g, _rectBtnSelect, "🔍 Change", Color.FromArgb(241, 245, 249), Color.FromArgb(30, 41, 59), _isHoverSelect, false);
		}

		private void DrawBadgePill(Graphics g, Rectangle rect, string text, Font font, Color bgColor, Color textColor, Color borderColor) {
			using(GraphicsPath path = GetRoundedRectangle(rect, LayoutManager.Scale(4)))
			using(SolidBrush brush = new SolidBrush(bgColor))
			using(Pen pen = new Pen(borderColor, 1))
			using(SolidBrush brushText = new SolidBrush(textColor)) {
				g.FillPath(brush, path);
				g.DrawPath(pen, path);
				StringFormat sf = new StringFormat() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
				g.DrawString(text, font, brushText, rect, sf);
			}
		}

		private void DrawPillButton(Graphics g, Rectangle rect, string text, Color bgColor, Color textColor, bool isHover, bool isPrimary) {
			Color fill = bgColor;
			if(isPrimary) {
				fill = isHover ? Color.FromArgb(29, 78, 216) : Color.FromArgb(37, 99, 235);
			}
			else {
				fill = isHover ? Color.FromArgb(226, 232, 240) : Color.FromArgb(241, 245, 249);
			}

			using(GraphicsPath path = GetRoundedRectangle(rect, LayoutManager.Scale(5)))
			using(SolidBrush brush = new SolidBrush(fill))
			using(Pen pen = new Pen(isPrimary ? Color.FromArgb(29, 78, 216) : Color.FromArgb(203, 213, 225), 1))
			using(Font font = new Font("Segoe UI", 8.5f, FontStyle.Bold))
			using(SolidBrush brushText = new SolidBrush(textColor)) {
				g.FillPath(brush, path);
				g.DrawPath(pen, path);
				StringFormat sf = new StringFormat() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
				g.DrawString(text, font, brushText, rect, sf);
			}
		}

		private GraphicsPath GetRoundedRectangle(Rectangle rect, int radius) {
			GraphicsPath path = new GraphicsPath();
			int diameter = radius * 2;
			if(diameter > rect.Width) diameter = rect.Width;
			if(diameter > rect.Height) diameter = rect.Height;

			path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
			path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
			path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
			path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
			path.CloseFigure();
			return path;
		}

		private string GetInitials(Patient pat) {
			if(pat == null) return "👤";
			string first = !string.IsNullOrWhiteSpace(pat.FName) ? pat.FName.Trim().Substring(0, 1).ToUpper() : "";
			string last = !string.IsNullOrWhiteSpace(pat.LName) ? pat.LName.Trim().Substring(0, 1).ToUpper() : "";
			string initials = first + last;
			return string.IsNullOrEmpty(initials) ? "👤" : initials;
		}
		#endregion Painting
	}
}
