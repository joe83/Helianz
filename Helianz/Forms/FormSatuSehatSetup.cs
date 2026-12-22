using System;
using System.Collections.Generic;
using System.Windows.Forms;
using CodeBase;
using Helianz.UI;
using HelianzBusiness;
using HelianzBusiness.WebBridges.SatuSehat;

namespace Helianz {
	public partial class FormSatuSehatSetup:FormODBase {
		private SatuSehatConfig _satuSehatConfigCur;
		private long _initialClinicNum;
		private bool _hasSavedSecret;
		private List<Clinic> _listClinics;

		public FormSatuSehatSetup(long clinicNum=0) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_initialClinicNum=clinicNum;
		}

		private void FormSatuSehatSetup_Load(object sender,EventArgs e) {
			comboEnvironment.Items.AddEnums<SatuSehatEnvironment>();
			_listClinics=new List<Clinic>();
			_listClinics.Add(new Clinic { ClinicNum=0,Abbr=Lan.g(this,"HQ / Default"),Description=Lan.g(this,"Headquarters / Default") });
			if(PrefC.HasClinicsEnabled) {
				_listClinics.AddRange(Clinics.GetDeepCopy(true));
			}
			comboClinic.Items.Clear();
			int selectedIdx=0;
			for(int i=0;i<_listClinics.Count;i++) {
				Clinic clinic=_listClinics[i];
				string label=clinic.ClinicNum==0 ? clinic.Abbr : clinic.Abbr+" ("+clinic.Description+")";
				comboClinic.Items.Add(label,clinic);
				if(clinic.ClinicNum==_initialClinicNum) {
					selectedIdx=i;
				}
			}
			comboClinic.SelectedIndex=selectedIdx;
			comboClinic.Enabled=_listClinics.Count>1;
			LoadClinicConfig(GetSelectedClinicNum());
		}

		private long GetSelectedClinicNum() {
			Clinic clinic=comboClinic.GetSelected<Clinic>();
			return clinic==null ? 0 : clinic.ClinicNum;
		}

		private void LoadClinicConfig(long clinicNum) {
			_satuSehatConfigCur=SatuSehatConfigs.GetForClinic(clinicNum);
			_hasSavedSecret=SatuSehatConfigs.HasClientSecret(clinicNum);
			if(_satuSehatConfigCur==null) {
				_satuSehatConfigCur=new SatuSehatConfig();
				_satuSehatConfigCur.IsNew=true;
				_satuSehatConfigCur.ClinicNum=clinicNum;
				_satuSehatConfigCur.Environment=SatuSehatEnvironment.Staging;
			}
			textClientId.Text=_satuSehatConfigCur.ClientId;
			textClientSecret.Text="";
			labelSecretStatus.Text=_hasSavedSecret
				? Lan.g(this,"Secret saved on server (leave blank to keep)")
				: Lan.g(this,"No secret saved yet");
			labelSecretStatus.ForeColor=_hasSavedSecret
				? System.Drawing.Color.FromArgb(0,102,204)
				: System.Drawing.Color.Gray;
			textOrganizationId.Text=_satuSehatConfigCur.OrganizationId;
			textLocationId.Text=_satuSehatConfigCur.LocationId;
			comboEnvironment.SetSelectedEnum(_satuSehatConfigCur.Environment);
			checkIsEnabled.Checked=_satuSehatConfigCur.IsEnabled;
			textNote.Text=_satuSehatConfigCur.Note;
			labelConnectionStatus.Visible=false;
		}

		private void comboClinic_SelectionChangeCommitted(object sender,EventArgs e) {
			LoadClinicConfig(GetSelectedClinicNum());
		}

		private void SetConnectionStatus(bool isSuccess,string message="") {
			if(isSuccess) {
				labelConnectionStatus.Text="\u2714 "+(string.IsNullOrEmpty(message) ? "Connected" : message);
				labelConnectionStatus.ForeColor=System.Drawing.Color.FromArgb(0,102,204);//Blue
			}
			else {
				labelConnectionStatus.Text="\u2718 "+(string.IsNullOrEmpty(message) ? "Failed" : message);
				labelConnectionStatus.ForeColor=System.Drawing.Color.Red;
			}
			labelConnectionStatus.Visible=true;
		}

		private void textClientId_TextChanged(object sender,EventArgs e) {
			labelConnectionStatus.Visible=false;
		}

		private void textClientSecret_TextChanged(object sender,EventArgs e) {
			labelConnectionStatus.Visible=false;
		}

		private void butTestConnection_Click(object sender,EventArgs e) {
			if(string.IsNullOrWhiteSpace(textClientId.Text)) {
				MsgBox.Show(this,"Client ID is required.");
				return;
			}
			if(string.IsNullOrWhiteSpace(textClientSecret.Text) && !_hasSavedSecret) {
				MsgBox.Show(this,"Client Secret is required.");
				return;
			}
			long clinicNum=GetSelectedClinicNum();
			string clientId=textClientId.Text.Trim();
			string clientSecret=textClientSecret.Text.Trim();
			string orgId=textOrganizationId.Text.Trim();
			SatuSehatEnvironment env=comboEnvironment.GetSelected<SatuSehatEnvironment>();
			Cursor=Cursors.WaitCursor;
			labelConnectionStatus.Visible=false;
			try {
				//Executed on the Middle-Tier server when ClientMT is active.
				string error=SatuSehatSync.TestConnectionWithCredentials(clinicNum,clientId,clientSecret,orgId,env);
				Cursor=Cursors.Default;
				if(string.IsNullOrEmpty(error)) {
					SetConnectionStatus(true,"Connected (via server)");
				}
				else {
					if(error.Length>60) { error=error.Substring(0,60)+"..."; }
					SetConnectionStatus(false,error);
				}
			}
			catch(Exception ex) {
				Cursor=Cursors.Default;
				string msg=ex.Message;
				if(msg.Length>60) { msg=msg.Substring(0,60)+"..."; }
				SetConnectionStatus(false,msg);
			}
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(string.IsNullOrWhiteSpace(textClientId.Text)) {
				MsgBox.Show(this,"Client ID is required.");
				return;
			}
			if(string.IsNullOrWhiteSpace(textClientSecret.Text) && !_hasSavedSecret) {
				MsgBox.Show(this,"Client Secret is required for a new clinic configuration.");
				return;
			}
			SatuSehatConfig configNew=_satuSehatConfigCur.Copy();
			configNew.ClinicNum=GetSelectedClinicNum();
			configNew.ClientId=textClientId.Text.Trim();
			configNew.OrganizationId=textOrganizationId.Text.Trim();
			configNew.LocationId=textLocationId.Text.Trim();
			configNew.Environment=comboEnvironment.GetSelected<SatuSehatEnvironment>();
			configNew.IsEnabled=checkIsEnabled.Checked;
			configNew.Note=textNote.Text;
			SatuSehatConfigs.SaveFromSetup(configNew,textClientSecret.Text.Trim());
			DialogResult=DialogResult.OK;
		}

		private void butCancel_Click(object sender,EventArgs e) {
			DialogResult=DialogResult.Cancel;
		}
	}
}
