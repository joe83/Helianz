using System;
using System.Collections.Generic;
using System.Windows.Forms;
using CodeBase;
using Helianz.UI;
using HelianzBusiness;
using HelianzBusiness.WebBridges.SatuSehat;

namespace Helianz {
	public partial class FormSatuSehatStatus:FormODBase {
		private Dictionary<long,string> _dictClinicAbbrs=new Dictionary<long,string>();

		public FormSatuSehatStatus() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormSatuSehatStatus_Load(object sender,EventArgs e) {
			comboFilter.Items.Add(Lan.g(this,"All"));
			comboFilter.Items.AddEnums<SatuSehatSyncStatus>();
			comboFilter.SelectedIndex=0;
			FillClinicCombo();
			FillGrid();
			UpdateStats();
			timerRefresh.Start();
		}

		private void FillClinicCombo() {
			_dictClinicAbbrs.Clear();
			_dictClinicAbbrs[0]=Lan.g(this,"HQ/Global");
			comboClinic.Items.Clear();
			comboClinic.Items.Add(Lan.g(this,"All Clinics"),-1L);
			comboClinic.Items.Add(Lan.g(this,"HQ / Global"),0L);
			if(PrefC.HasClinicsEnabled) {
				List<Clinic> listClinics=Clinics.GetDeepCopy(true);
				foreach(Clinic clinic in listClinics) {
					_dictClinicAbbrs[clinic.ClinicNum]=clinic.Abbr;
					comboClinic.Items.Add(clinic.Abbr,clinic.ClinicNum);
				}
			}
			comboClinic.SelectedIndex=0;
		}

		private long GetSelectedClinicNum() {
			if(comboClinic.SelectedIndex<=0) {
				return -1;
			}
			return comboClinic.GetSelected<long>();
		}

		private void FillGrid() {
			long clinicNum=GetSelectedClinicNum();
			List<SatuSehatStatus> listStatuses=SatuSehatStatuses.GetPage(0,500,clinicNum);
			if(comboFilter.SelectedIndex>0) {
				SatuSehatSyncStatus filterStatus=comboFilter.GetSelected<SatuSehatSyncStatus>();
				listStatuses=listStatuses.FindAll(x => x.SyncStatus==filterStatus);
			}
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col;
			col=new GridColumn(Lan.g(this,"Clinic"),90);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"PatNum"),65);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Resource Type"),105);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Local Resource ID"),110);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"IHS ID"),165);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Status"),75);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Last Sync"),135);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Retry"),45);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Error"),200);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			for(int i=0;i<listStatuses.Count;i++) {
				SatuSehatStatus rowStatus=listStatuses[i];
				string clinicLabel=_dictClinicAbbrs.ContainsKey(rowStatus.ClinicNum)
					? _dictClinicAbbrs[rowStatus.ClinicNum]
					: rowStatus.ClinicNum.ToString();
				GridRow row=new GridRow();
				row.Cells.Add(clinicLabel);
				row.Cells.Add(rowStatus.PatNum.ToString());
				row.Cells.Add(rowStatus.ResourceType.ToString());
				row.Cells.Add(rowStatus.LocalResourceId.ToString());
				row.Cells.Add(rowStatus.IhsId);
				row.Cells.Add(rowStatus.SyncStatus.ToString());
				if(rowStatus.LastSyncAt.Year>1880) {
					row.Cells.Add(rowStatus.LastSyncAt.ToString());
				}
				else {
					row.Cells.Add("");
				}
				row.Cells.Add(rowStatus.RetryCount.ToString());
				row.Cells.Add(rowStatus.ErrorMessage);
				row.Tag=rowStatus;
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void comboFilter_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGrid();
		}

		private void comboClinic_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGrid();
			UpdateStats();
		}

		private void timerRefresh_Tick(object sender,EventArgs e) {
			FillGrid();
			UpdateStats();
		}

		private void UpdateStats() {
			try {
				SatuSehatSyncStats stats=SatuSehatStatuses.GetSyncStats(GetSelectedClinicNum());
				labelStats.Text=Lan.g(this,"Pending")+": "+stats.Pending
					+"  |  "+Lan.g(this,"Synced")+": "+stats.Synced
					+"  |  "+Lan.g(this,"Failed")+": "+stats.Failed
					+"  |  "+Lan.g(this,"Skipped")+": "+stats.Skipped
					+"  \u2014  "+Lan.g(this,"Auto-sync every 5 min (via MT server)");
			}
			catch { }
		}

		private void butSyncNow_Click(object sender,EventArgs e) {
			long clinicNum=GetSelectedClinicNum();
			if(clinicNum>=0) {
				SatuSehatConfig cfg=SatuSehatConfigs.GetForClinic(clinicNum);
				if(cfg==null || !cfg.IsEnabled) {
					MsgBox.Show(this,"SatuSehat integration is not enabled for the selected clinic. Open Settings to configure it.");
					return;
				}
			}
			else if(!SatuSehatConfigs.HasAnyEnabled()) {
				MsgBox.Show(this,"No clinic has SatuSehat integration enabled. Open Settings, fill in credentials, check 'Enabled', then click Save.");
				return;
			}
			Cursor=Cursors.WaitCursor;
			try {
				int count=SatuSehatSync.ProcessPendingQueue(50,clinicNum);
				Cursor=Cursors.Default;
				MsgBox.Show(this,"Sync complete. Processed "+count.ToString()+" item(s).");
			}
			catch(Exception ex) {
				Cursor=Cursors.Default;
				MsgBox.Show(this,"Sync error: "+ex.Message);
			}
			FillGrid();
			UpdateStats();
		}

		private void butSettings_Click(object sender,EventArgs e) {
			long selectedClinic=GetSelectedClinicNum();
			using FormSatuSehatSetup formSatuSehatSetup=new FormSatuSehatSetup(selectedClinic>=0 ? selectedClinic : 0);
			formSatuSehatSetup.ShowDialog();
		}

		private void butDemoData_Click(object sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"This will insert demo Indonesian patients with appointments and procedures, "
				+"then enqueue them for SatuSehat sync.\r\nContinue?"))
			{
				return;
			}
			Cursor=Cursors.WaitCursor;
			try {
				int created=SatuSehatDemoData.CreateDemoData();
				Cursor=Cursors.Default;
				if(created==0) {
					MsgBox.Show(this,"All demo patients already exist (identified by NIK). No new records were inserted.");
				}
				else {
					MsgBox.Show(this,created.ToString()+" demo patient(s) created with appointments, procedures, and sync queue entries.");
				}
			}
			catch(Exception ex) {
				Cursor=Cursors.Default;
				MsgBox.Show(this,"Error creating demo data: "+ex.ToString());
			}
			FillGrid();
			UpdateStats();
		}

		private void butClearDemo_Click(object sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"This will soft-delete all demo patients (identified by demo NIK numbers) "
				+"and remove their appointments, procedures, and sync queue entries.\r\nContinue?"))
			{
				return;
			}
			Cursor=Cursors.WaitCursor;
			try {
				int removed=SatuSehatDemoData.ClearDemoData();
				Cursor=Cursors.Default;
				MsgBox.Show(this,removed.ToString()+" demo patient(s) cleared.");
			}
			catch(Exception ex) {
				Cursor=Cursors.Default;
				MsgBox.Show(this,"Error clearing demo data: "+ex.Message);
			}
			FillGrid();
			UpdateStats();
		}

		private void butClose_Click(object sender,EventArgs e) {
			timerRefresh.Stop();
			Close();
		}
	}
}
