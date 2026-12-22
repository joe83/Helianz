using CodeBase;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

namespace HelianzBusiness.WebBridges.SatuSehat {
	///<summary>Orchestrates the SatuSehat sync queue across one or more clinic branches.
	///All outbound API calls run on the Middle-Tier server when ClientMT is active.</summary>
	public class SatuSehatSync {

		#region Middle-Tier Routed Public Entry Points

		///<summary>Tests SatuSehat OAuth2 credentials on the server (so ClientSecret never leaves the server).
		///If <paramref name="newClientSecret"/> is blank, tests using the saved encrypted secret for <paramref name="clinicNum"/>.
		///Returns empty string on success, or an error message on failure.</summary>
		public static string TestConnectionWithCredentials(long clinicNum,string clientId,string newClientSecret,
			string organizationId,SatuSehatEnvironment environment)
		{
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetString(MethodBase.GetCurrentMethod(),clinicNum,clientId,newClientSecret,organizationId,environment);
			}
			try {
				SatuSehatConfigs.EnsureTables();
				string secretToUse=(newClientSecret ?? "").Trim();
				if(string.IsNullOrEmpty(secretToUse)) {
					SatuSehatConfig saved=SatuSehatConfigs.GetForClinicInternal(clinicNum);
					if(saved==null || string.IsNullOrEmpty(saved.ClientSecret)) {
						return "Client Secret is required.";
					}
					secretToUse=saved.ClientSecret;
				}
				if(string.IsNullOrWhiteSpace(clientId)) {
					return "Client ID is required.";
				}
				SatuSehatConfig configTest=new SatuSehatConfig {
					ClinicNum=clinicNum,
					ClientId=clientId.Trim(),
					ClientSecret=secretToUse,
					OrganizationId=(organizationId ?? "").Trim(),
					Environment=environment,
				};
				SatuSehatApi api=new SatuSehatApi(configTest,persistToken:false);
				string token=api.GetAccessToken();
				return string.IsNullOrEmpty(token) ? "No token returned" : "";
			}
			catch(Exception ex) {
				return ex.Message;
			}
		}

		///<summary>Tries to acquire per-clinic DB sync locks and process up to <paramref name="maxBatch"/> pending rows per enabled clinic.
		///Safe to call concurrently from multiple hosts — forwarded to the Middle-Tier server when running in ClientMT mode.</summary>
		public static bool TryProcessPendingQueue(int maxBatch=50) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),maxBatch);
			}
			SatuSehatConfigs.EnsureTables();
			List<SatuSehatConfig> listConfigs=SatuSehatConfigs.GetAllEnabledInternal();
			if(listConfigs.Count==0) {
				return false;
			}
			string hostName=System.Environment.MachineName;
			bool anyAcquired=false;
			foreach(SatuSehatConfig config in listConfigs) {
				if(!SatuSehatConfigs.TryAcquireSyncLock(config.SatuSehatConfigNum,hostName)) {
					continue;//Another worker holds a fresh lock for this clinic.
				}
				anyAcquired=true;
				try {
					ProcessClinicQueue(config,maxBatch);
				}
				catch {
					//Isolate branch failures so other clinics keep syncing.
				}
				finally {
					SatuSehatConfigs.ReleaseSyncLock(config.SatuSehatConfigNum);
				}
			}
			return anyAcquired;
		}

		///<summary>Processes up to <paramref name="maxBatch"/> pending or failed rows from satusehatstatus.
		///Pass <paramref name="clinicNum"/> >= 0 to process a single clinic branch, or -1 for all enabled branches.
		///Forwarded to the Middle-Tier server when running in ClientMT mode.</summary>
		public static int ProcessPendingQueue(int maxBatch=50,long clinicNum=-1) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetInt(MethodBase.GetCurrentMethod(),maxBatch,clinicNum);
			}
			SatuSehatConfigs.EnsureTables();
			List<SatuSehatConfig> listConfigs;
			if(clinicNum>=0) {
				SatuSehatConfig single=SatuSehatConfigs.GetForClinicInternal(clinicNum);
				if(single==null || !single.IsEnabled) {
					return 0;
				}
				listConfigs=new List<SatuSehatConfig> { single };
			}
			else {
				listConfigs=SatuSehatConfigs.GetAllEnabledInternal();
				if(listConfigs.Count==0) {
					return 0;
				}
			}
			int totalSuccess=0;
			foreach(SatuSehatConfig config in listConfigs) {
				try {
					totalSuccess+=ProcessClinicQueue(config,maxBatch);
				}
				catch {
					//Isolate branch failures so other clinics keep syncing.
				}
			}
			return totalSuccess;
		}

		#endregion Middle-Tier Routed Public Entry Points

		#region Safe Clinical Enqueue Helpers

		///<summary>Non-blocking hook to enqueue a completed appointment (and its Patient if not yet queued).</summary>
		public static void TryEnqueueAppointment(Appointment apt) {
			Meth.NoCheckMiddleTierRole();
			if(apt==null || apt.AptNum<=0 || apt.PatNum<=0 || apt.AptStatus!=ApptStatus.Complete) {
				return;
			}
			try {
				if(!SatuSehatConfigs.HasAnyEnabled()) {
					return;
				}
				EnsurePatientQueued(apt.PatNum);
				SatuSehatStatuses.Enqueue(apt.PatNum,SatuSehatResourceType.Encounter,apt.AptNum,apt.ClinicNum);
			}
			catch {
				//Never break appointment workflow because of SatuSehat enqueue issues.
			}
		}

		///<summary>Non-blocking hook to enqueue completed procedures (and linked ICD-10 Condition / Encounter / Patient).</summary>
		public static void TryEnqueueProcedures(List<Procedure> listProcedures) {
			Meth.NoCheckMiddleTierRole();
			if(listProcedures==null || listProcedures.Count==0) {
				return;
			}
			try {
				if(!SatuSehatConfigs.HasAnyEnabled()) {
					return;
				}
				HashSet<long> setPatientsQueued=new HashSet<long>();
				HashSet<long> setAptsQueued=new HashSet<long>();
				foreach(Procedure proc in listProcedures) {
					if(proc==null || proc.ProcNum<=0 || proc.PatNum<=0 || proc.ProcStatus!=ProcStat.C) {
						continue;
					}
					if(setPatientsQueued.Add(proc.PatNum)) {
						EnsurePatientQueued(proc.PatNum);
					}
					if(proc.AptNum>0 && setAptsQueued.Add(proc.AptNum)) {
						SatuSehatStatus encExisting=SatuSehatStatuses.GetForResource(proc.PatNum,SatuSehatResourceType.Encounter,proc.AptNum);
						if(encExisting==null || encExisting.SyncStatus==SatuSehatSyncStatus.Failed || encExisting.SyncStatus==SatuSehatSyncStatus.Skipped) {
							SatuSehatStatuses.Enqueue(proc.PatNum,SatuSehatResourceType.Encounter,proc.AptNum,proc.ClinicNum);
						}
					}
					if(!string.IsNullOrWhiteSpace(proc.DiagnosticCode)) {
						SatuSehatStatuses.Enqueue(proc.PatNum,SatuSehatResourceType.Condition,proc.ProcNum,proc.ClinicNum);
					}
					SatuSehatStatuses.Enqueue(proc.PatNum,SatuSehatResourceType.Procedure,proc.ProcNum,proc.ClinicNum);
				}
			}
			catch {
				//Never break procedure completion workflow because of SatuSehat enqueue issues.
			}
		}

		///<summary>Non-blocking hook to enqueue only the ICD-10 Condition when DiagnosticCode changes on an already-completed procedure.</summary>
		public static void TryEnqueueConditionForProcedure(Procedure proc) {
			Meth.NoCheckMiddleTierRole();
			if(proc==null || proc.ProcNum<=0 || proc.PatNum<=0 || proc.ProcStatus!=ProcStat.C || string.IsNullOrWhiteSpace(proc.DiagnosticCode)) {
				return;
			}
			try {
				if(!SatuSehatConfigs.HasAnyEnabled()) {
					return;
				}
				EnsurePatientQueued(proc.PatNum);
				if(proc.AptNum>0) {
					SatuSehatStatus encExisting=SatuSehatStatuses.GetForResource(proc.PatNum,SatuSehatResourceType.Encounter,proc.AptNum);
					if(encExisting==null || encExisting.SyncStatus==SatuSehatSyncStatus.Failed || encExisting.SyncStatus==SatuSehatSyncStatus.Skipped) {
						SatuSehatStatuses.Enqueue(proc.PatNum,SatuSehatResourceType.Encounter,proc.AptNum,proc.ClinicNum);
					}
				}
				SatuSehatStatuses.Enqueue(proc.PatNum,SatuSehatResourceType.Condition,proc.ProcNum,proc.ClinicNum);
			}
			catch {
				//Never break procedure save workflow because of SatuSehat enqueue issues.
			}
		}

		///<summary>Non-blocking hook to enqueue a vital sign record as a FHIR Observation.</summary>
		public static void TryEnqueueVitalsign(Vitalsign vs) {
			Meth.NoCheckMiddleTierRole();
			if(vs==null || vs.VitalsignNum<=0 || vs.PatNum<=0) {
				return;
			}
			try {
				if(!SatuSehatConfigs.HasAnyEnabled()) {
					return;
				}
				EnsurePatientQueued(vs.PatNum);
				long clinicNum=0;
				Patient pat=Patients.GetPat(vs.PatNum);
				if(pat!=null) {
					clinicNum=pat.ClinicNum;
				}
				SatuSehatStatuses.Enqueue(vs.PatNum,SatuSehatResourceType.Observation,vs.VitalsignNum,clinicNum);
			}
			catch {
				//Never break vital sign save workflow because of SatuSehat enqueue issues.
			}
		}

		private static void EnsurePatientQueued(long patNum) {
			Meth.NoCheckMiddleTierRole();
			SatuSehatStatus patStatus=SatuSehatStatuses.GetForResource(patNum,SatuSehatResourceType.Patient,patNum);
			if(patStatus==null || string.IsNullOrEmpty(patStatus.IhsId)) {
				if(patStatus==null || patStatus.SyncStatus==SatuSehatSyncStatus.Failed || patStatus.SyncStatus==SatuSehatSyncStatus.Skipped) {
					SatuSehatStatuses.Enqueue(patNum,SatuSehatResourceType.Patient,patNum,0);
				}
			}
		}

		#endregion Safe Clinical Enqueue Helpers

		#region Per-Clinic Queue Processing

		private static int ProcessClinicQueue(SatuSehatConfig config,int maxBatch) {
			Meth.NoCheckMiddleTierRole();
			if(config==null || !config.IsEnabled || string.IsNullOrWhiteSpace(config.ClientId) || string.IsNullOrWhiteSpace(config.ClientSecret)) {
				return 0;
			}
			SatuSehatApi api=new SatuSehatApi(config);
			List<SatuSehatStatus> listPending=SatuSehatStatuses.GetPendingQueue(maxBatch,config.ClinicNum);
			int successCount=0;
			//Track patients whose IHS ID lookup failed this run so dependent rows aren't cascade-failed.
			HashSet<long> setFailedPatNums=new HashSet<long>();
			//Track "PatNum:AptNum" for encounters that failed so dependent Condition/Procedure rows wait.
			HashSet<string> setFailedAptKeys=new HashSet<string>();
			foreach(SatuSehatStatus statusRow in listPending) {
				if(statusRow.ResourceType!=SatuSehatResourceType.Patient
					&& setFailedPatNums.Contains(statusRow.PatNum))
				{
					continue;
				}
				if(statusRow.ResourceType==SatuSehatResourceType.Condition
					|| statusRow.ResourceType==SatuSehatResourceType.Procedure)
				{
					Procedure proc=Procedures.GetOneProc(statusRow.LocalResourceId,false);
					if(proc!=null && proc.AptNum>0) {
						string aptKey=statusRow.PatNum+":"+proc.AptNum;
						if(setFailedAptKeys.Contains(aptKey)) {
							continue;
						}
					}
				}
				try {
					string ihsId=SyncResource(api,config,statusRow);
					SatuSehatStatuses.MarkSynced(statusRow.SatuSehatStatusNum,ihsId);
					successCount++;
				}
				catch(Exception ex) {
					if(statusRow.ResourceType==SatuSehatResourceType.Patient) {
						setFailedPatNums.Add(statusRow.PatNum);
					}
					else if(statusRow.ResourceType==SatuSehatResourceType.Encounter) {
						setFailedAptKeys.Add(statusRow.PatNum+":"+statusRow.LocalResourceId);
					}
					SatuSehatStatuses.MarkFailed(statusRow.SatuSehatStatusNum,ex.Message);
				}
			}
			return successCount;
		}

		///<summary>Dispatches a single status row to the appropriate resource-specific sync handler.</summary>
		private static string SyncResource(SatuSehatApi api,SatuSehatConfig config,SatuSehatStatus statusRow) {
			switch(statusRow.ResourceType) {
				case SatuSehatResourceType.Patient:
					return SyncPatient(api,statusRow);
				case SatuSehatResourceType.Encounter:
					return SyncEncounter(api,config,statusRow);
				case SatuSehatResourceType.Condition:
					return SyncCondition(api,config,statusRow);
				case SatuSehatResourceType.Procedure:
					return SyncProcedure(api,config,statusRow);
				case SatuSehatResourceType.Observation:
					return SyncObservation(api,config,statusRow);
				default:
					throw new ODException("SatuSehatSync: unhandled resource type "+statusRow.ResourceType);
			}
		}

		///<summary>Looks up the patient's IHS ID using their NIK stored in the patient record.</summary>
		private static string SyncPatient(SatuSehatApi api,SatuSehatStatus statusRow) {
			Patient patient=Patients.GetPat(statusRow.PatNum);
			if(patient==null) {
				throw new ODException("Patient not found: PatNum="+statusRow.PatNum);
			}
			string nik=GetPatientNik(patient);
			if(string.IsNullOrWhiteSpace(nik)) {
				throw new ODException("Patient PatNum="+statusRow.PatNum+" has no NIK; cannot look up IHS ID.");
			}
			string ihsId=api.SearchPatientByNik(nik.Trim());
			if(string.IsNullOrEmpty(ihsId)) {
				throw new ODException("SatuSehat returned no patient match for NIK "+nik);
			}
			return ihsId;
		}

		///<summary>Pushes an Encounter (appointment visit) to SatuSehat using the branch config.</summary>
		private static string SyncEncounter(SatuSehatApi api,SatuSehatConfig config,SatuSehatStatus statusRow) {
			SatuSehatStatus patientStatus=SatuSehatStatuses.GetForResource(statusRow.PatNum,SatuSehatResourceType.Patient,statusRow.PatNum);
			if(patientStatus==null || string.IsNullOrEmpty(patientStatus.IhsId)) {
				throw new ODException("Patient IHS ID not yet synced for PatNum="+statusRow.PatNum+". Sync Patient first.");
			}
			Appointment apt=Appointments.GetOneApt(statusRow.LocalResourceId);
			if(apt==null) {
				throw new ODException("Appointment not found: AptNum="+statusRow.LocalResourceId);
			}
			string practitionerName;
			string practitionerIhsId=ResolvePractitionerIhsId(api,apt.ProvNum,out practitionerName);
			if(string.IsNullOrEmpty(practitionerIhsId)) {
				throw new ODException("Practitioner IHS ID could not be resolved for ProvNum="+apt.ProvNum
					+". Ensure the provider has a valid NationalProvID (NIK or IHS ID) and is registered in SatuSehat.");
			}
			string locationId=config.LocationId;
			if(string.IsNullOrEmpty(locationId)) {
				locationId=api.GetOrganizationFirstLocationId(config.OrganizationId);
			}
			if(string.IsNullOrEmpty(locationId)) {
				locationId=api.CreateOrganizationLocation(config.OrganizationId);
				if(string.IsNullOrEmpty(locationId)) {
					throw new ODException("No Location ID could be found or created for organization "+config.OrganizationId
						+". Set LocationId manually in SatuSehat Setup for ClinicNum="+config.ClinicNum+".");
				}
			}
			if(locationId!=config.LocationId) {
				SatuSehatConfigs.UpdateLocationId(config.SatuSehatConfigNum,locationId);
				config.LocationId=locationId;
			}
			//Attach linked Condition reference only when already synced (avoid dangling empty references).
			string conditionIhsId="";
			string diagnosisCode="";
			List<Procedure> listProcs=Procedures.GetProcsForSingle(apt.AptNum,false);
			foreach(Procedure proc in listProcs) {
				if(!string.IsNullOrEmpty(proc.DiagnosticCode)) {
					SatuSehatStatus condStatus=SatuSehatStatuses.GetForResource(statusRow.PatNum,SatuSehatResourceType.Condition,proc.ProcNum);
					if(condStatus!=null && !string.IsNullOrEmpty(condStatus.IhsId)) {
						conditionIhsId=condStatus.IhsId;
						diagnosisCode=proc.DiagnosticCode.Trim();
						break;
					}
				}
			}
			string locationDisplay=ResolveLocationDisplay(config.ClinicNum);
			string fhirJson=BuildEncounterJson(apt,patientStatus.IhsId,config.OrganizationId,
				practitionerIhsId,practitionerName,locationId,locationDisplay,conditionIhsId,diagnosisCode);
			return api.SendResource("Encounter",fhirJson,statusRow.IhsId);
		}

		///<summary>Pushes a Condition (ICD-10 diagnosis) to SatuSehat. Requires linked Encounter IHS ID.</summary>
		private static string SyncCondition(SatuSehatApi api,SatuSehatConfig config,SatuSehatStatus statusRow) {
			SatuSehatStatus patientStatus=SatuSehatStatuses.GetForResource(statusRow.PatNum,SatuSehatResourceType.Patient,statusRow.PatNum);
			if(patientStatus==null || string.IsNullOrEmpty(patientStatus.IhsId)) {
				throw new ODException("Patient IHS ID not yet synced for PatNum="+statusRow.PatNum);
			}
			Procedure proc=Procedures.GetOneProc(statusRow.LocalResourceId,false);
			if(proc==null) {
				throw new ODException("Procedure not found: ProcNum="+statusRow.LocalResourceId);
			}
			if(string.IsNullOrWhiteSpace(proc.DiagnosticCode)) {
				throw new ODException("Procedure ProcNum="+proc.ProcNum+" has no ICD-10 DiagnosticCode.");
			}
			string encounterIhsId="";
			if(proc.AptNum>0) {
				SatuSehatStatus encStatus=SatuSehatStatuses.GetForResource(statusRow.PatNum,SatuSehatResourceType.Encounter,proc.AptNum);
				if(encStatus!=null) {
					encounterIhsId=encStatus.IhsId;
				}
			}
			if(string.IsNullOrEmpty(encounterIhsId)) {
				throw new ODException("Encounter IHS ID not yet synced for AptNum="+proc.AptNum+". Sync Encounter first.");
			}
			string fhirJson=BuildConditionJson(proc,patientStatus.IhsId,config.OrganizationId,encounterIhsId);
			string conditionIhsId=api.SendResource("Condition",fhirJson,statusRow.IhsId);
			//SATUSEHAT Rule 10457: finalized Encounters must include Encounter.diagnosis referencing a real Condition.
			//Now that Condition exists, upgrade the linked Encounter to "finished" with this diagnosis reference.
			if(proc.AptNum>0 && !string.IsNullOrEmpty(encounterIhsId)) {
				TryFinalizeEncounterWithCondition(api,config,proc.PatNum,proc.AptNum,patientStatus.IhsId,
					encounterIhsId,conditionIhsId,proc.DiagnosticCode.Trim());
			}
			return conditionIhsId;
		}

		private static void TryFinalizeEncounterWithCondition(SatuSehatApi api,SatuSehatConfig config,
			long patNum,long aptNum,string patientIhsId,string encounterIhsId,string conditionIhsId,string diagnosisCode)
		{
			try {
				Appointment apt=Appointments.GetOneApt(aptNum);
				if(apt==null || apt.AptStatus!=ApptStatus.Complete) {
					return;
				}
				string practitionerName;
				string practitionerIhsId=ResolvePractitionerIhsId(api,apt.ProvNum,out practitionerName);
				if(string.IsNullOrEmpty(practitionerIhsId) || string.IsNullOrEmpty(config.LocationId)) {
					return;
				}
				string locationDisplay=ResolveLocationDisplay(config.ClinicNum);
				string encounterJson=BuildEncounterJson(apt,patientIhsId,config.OrganizationId,
					practitionerIhsId,practitionerName,config.LocationId,locationDisplay,conditionIhsId,diagnosisCode);
				api.SendResource("Encounter",encounterJson,encounterIhsId);
			}
			catch {
				//Keep the synced Condition; Encounter stays valid as "in-progress" and can be finalized on retry.
			}
		}

		private static string ResolveLocationDisplay(long clinicNum) {
			if(clinicNum>0) {
				Clinic clinic=Clinics.GetClinicNoCache(clinicNum);
				if(clinic!=null && !string.IsNullOrWhiteSpace(clinic.Description)) {
					return clinic.Description.Trim();
				}
			}
			return "Poli Gigi";
		}

		///<summary>Formats a DateTime as ISO-8601 using InvariantCulture so id-ID never replaces ':' with '.'.</summary>
		private static string FormatFhirDateTime(DateTime dt) {
			return dt.ToString("yyyy-MM-ddTHH:mm:sszzz",CultureInfo.InvariantCulture);
		}

		///<summary>Pushes a Procedure (completed dental procedure) to SatuSehat.</summary>
		private static string SyncProcedure(SatuSehatApi api,SatuSehatConfig config,SatuSehatStatus statusRow) {
			SatuSehatStatus patientStatus=SatuSehatStatuses.GetForResource(statusRow.PatNum,SatuSehatResourceType.Patient,statusRow.PatNum);
			if(patientStatus==null || string.IsNullOrEmpty(patientStatus.IhsId)) {
				throw new ODException("Patient IHS ID not yet synced for PatNum="+statusRow.PatNum);
			}
			Procedure proc=Procedures.GetOneProc(statusRow.LocalResourceId,false);
			if(proc==null) {
				throw new ODException("Procedure not found: ProcNum="+statusRow.LocalResourceId);
			}
			string encounterIhsId="";
			if(proc.AptNum>0) {
				SatuSehatStatus encStatus=SatuSehatStatuses.GetForResource(statusRow.PatNum,SatuSehatResourceType.Encounter,proc.AptNum);
				if(encStatus!=null) {
					encounterIhsId=encStatus.IhsId;
				}
			}
			if(string.IsNullOrEmpty(encounterIhsId)) {
				throw new ODException("Encounter IHS ID not yet synced for AptNum="+proc.AptNum+". Sync Encounter first.");
			}
			string practitionerName;
			string practitionerIhsId=ResolvePractitionerIhsId(api,proc.ProvNum,out practitionerName);
			ProcedureCode procCode=ProcedureCodes.GetProcCode(proc.CodeNum);
			string fhirJson=BuildProcedureJson(proc,patientStatus.IhsId,config.OrganizationId,encounterIhsId,procCode,practitionerIhsId,practitionerName);
			return api.SendResource("Procedure",fhirJson,statusRow.IhsId);
		}

		///<summary>Pushes an Observation (vital sign) to SatuSehat with SI metric units (cm/kg).</summary>
		private static string SyncObservation(SatuSehatApi api,SatuSehatConfig config,SatuSehatStatus statusRow) {
			SatuSehatStatus patientStatus=SatuSehatStatuses.GetForResource(statusRow.PatNum,SatuSehatResourceType.Patient,statusRow.PatNum);
			if(patientStatus==null || string.IsNullOrEmpty(patientStatus.IhsId)) {
				throw new ODException("Patient IHS ID not yet synced for PatNum="+statusRow.PatNum);
			}
			string encounterIhsId=FindLatestSyncedEncounterId(statusRow.PatNum);
			string fhirJson=BuildObservationJson(statusRow.LocalResourceId,patientStatus.IhsId,config.OrganizationId,encounterIhsId);
			return api.SendResource("Observation",fhirJson,statusRow.IhsId);
		}

		private static string ResolvePractitionerIhsId(SatuSehatApi api,long provNum,out string practitionerName) {
			practitionerName="";
			if(provNum<=0) {
				return "";
			}
			Provider prov=Providers.GetProvFromDb(provNum);
			if(prov==null) {
				return "";
			}
			practitionerName=(prov.LName+" "+prov.FName).Trim();
			if(string.IsNullOrWhiteSpace(prov.NationalProvID)) {
				return "";
			}
			string natId=prov.NationalProvID.Trim();
			//Convention: length < 16 → already an IHS ID; length == 16 → NIK to resolve via SatuSehat API.
			if(natId.Length<16) {
				return natId;
			}
			return api.SearchPractitionerByNik(natId);
		}

		private static string FindLatestSyncedEncounterId(long patNum) {
			List<SatuSehatStatus> list=SatuSehatStatuses.GetForPatient(patNum);
			foreach(SatuSehatStatus row in list) {
				if(row.ResourceType==SatuSehatResourceType.Encounter
					&& row.SyncStatus==SatuSehatSyncStatus.Synced
					&& !string.IsNullOrEmpty(row.IhsId))
				{
					return row.IhsId;
				}
			}
			return "";
		}

		private static string GetPatientNik(Patient patient) {
			return patient.Nik;
		}

		#endregion Per-Clinic Queue Processing

		#region FHIR JSON Builders

		private static string BuildEncounterJson(Appointment apt,string patientIhsId,string orgId,
			string practitionerIhsId,string practitionerName,string locationId,string locationDisplay,
			string conditionIhsId,string diagnosisCode)
		{
			string status=MapAppointmentStatusToEncounterStatus(apt.AptStatus);
			//SATUSEHAT Rule 10457: status="finished" requires Encounter.diagnosis.
			//If no Condition IHS ID exists yet, create Encounter as "in-progress" first; SyncCondition will PUT "finished" once Condition is created.
			if(status=="finished" && string.IsNullOrEmpty(conditionIhsId)) {
				status="in-progress";
			}
			int slotMinutes=apt.Pattern==null ? 30 : Math.Max(apt.Pattern.Length*5,5);
			string startStr=FormatFhirDateTime(apt.AptDateTime);
			string endStr=FormatFhirDateTime(apt.AptDateTime.AddMinutes(slotMinutes));
			string midStr=FormatFhirDateTime(apt.AptDateTime.AddMinutes(Math.Max(slotMinutes-5,1)));
			var statusHistory=new JArray {
				new JObject {
					["status"]="arrived",
					["period"]=new JObject { ["start"]=startStr, ["end"]=startStr }
				},
				new JObject {
					["status"]="in-progress",
					["period"]=new JObject { ["start"]=startStr, ["end"]=status=="finished" ? midStr : endStr }
				}
			};
			if(status=="finished" || status=="cancelled" || status=="planned") {
				statusHistory.Add(new JObject {
					["status"]=status,
					["period"]=new JObject { ["start"]=startStr, ["end"]=endStr }
				});
			}
			var participantIndividual=new JObject { ["reference"]="Practitioner/"+practitionerIhsId };
			if(!string.IsNullOrEmpty(practitionerName)) {
				participantIndividual["display"]=practitionerName;
			}
			var participant=new JArray(new JObject {
				["type"]=new JArray(new JObject {
					["coding"]=new JArray(new JObject {
						["system"]="http://terminology.hl7.org/CodeSystem/v3-ParticipationType",
						["code"]="ATND",
						["display"]="attender"
					})
				}),
				["individual"]=participantIndividual
			});
			var location=new JArray(new JObject {
				["location"]=new JObject {
					["reference"]="Location/"+locationId,
					["display"]=string.IsNullOrWhiteSpace(locationDisplay) ? "Poli Gigi" : locationDisplay
				}
			});
			var obj=new JObject {
				["resourceType"]="Encounter",
				["identifier"]=new JArray(new JObject {
					["system"]="http://sys-ids.kemkes.go.id/encounter/"+orgId,
					["value"]=apt.AptNum.ToString()
				}),
				["status"]=status,
				["statusHistory"]=statusHistory,
				["class"]=new JObject {
					["system"]="http://terminology.hl7.org/CodeSystem/v3-ActCode",
					["code"]="AMB",
					["display"]="ambulatory"
				},
				["subject"]=new JObject { ["reference"]="Patient/"+patientIhsId },
				["participant"]=participant,
				["period"]=new JObject { ["start"]=startStr, ["end"]=endStr },
				["location"]=location,
				["serviceProvider"]=new JObject { ["reference"]="Organization/"+orgId }
			};
			//Only attach diagnosis when a real Condition IHS reference exists (strict FHIR validation).
			if(!string.IsNullOrEmpty(conditionIhsId)) {
				var diagCondition=new JObject { ["reference"]="Condition/"+conditionIhsId };
				if(!string.IsNullOrEmpty(diagnosisCode)) {
					diagCondition["display"]=diagnosisCode;
				}
				obj["diagnosis"]=new JArray(new JObject {
					["condition"]=diagCondition,
					["use"]=new JObject {
						["coding"]=new JArray(new JObject {
							["system"]="http://terminology.hl7.org/CodeSystem/diagnosis-role",
							["code"]="DD",
							["display"]="Discharge diagnosis"
						})
					},
					["rank"]=1
				});
			}
			return obj.ToString();
		}

		private static string BuildConditionJson(Procedure proc,string patientIhsId,string orgId,string encounterIhsId) {
			string icd10Code=proc.DiagnosticCode.Trim();
			string icd10Display=icd10Code;
			try {
				Icd10 icd=Icd10s.GetByCode(icd10Code);
				if(icd!=null && !string.IsNullOrWhiteSpace(icd.Description)) {
					icd10Display=icd.Description.Trim();
				}
			}
			catch { }
			var obj=new JObject {
				["resourceType"]="Condition",
				["clinicalStatus"]=new JObject {
					["coding"]=new JArray(new JObject {
						["system"]="http://terminology.hl7.org/CodeSystem/condition-clinical",
						["code"]="active",
						["display"]="Active"
					})
				},
				["verificationStatus"]=new JObject {
					["coding"]=new JArray(new JObject {
						["system"]="http://terminology.hl7.org/CodeSystem/condition-ver-status",
						["code"]="confirmed",
						["display"]="Confirmed"
					})
				},
				["category"]=new JArray(new JObject {
					["coding"]=new JArray(new JObject {
						["system"]="http://terminology.hl7.org/CodeSystem/condition-category",
						["code"]="encounter-diagnosis",
						["display"]="Encounter Diagnosis"
					})
				}),
				["code"]=new JObject {
					["coding"]=new JArray(new JObject {
						["system"]="http://hl7.org/fhir/sid/icd-10",
						["code"]=icd10Code,
						["display"]=icd10Display
					}),
					["text"]=icd10Display
				},
				["subject"]=new JObject { ["reference"]="Patient/"+patientIhsId }
			};
			if(!string.IsNullOrEmpty(encounterIhsId)) {
				obj["encounter"]=new JObject { ["reference"]="Encounter/"+encounterIhsId };
			}
			if(proc!=null && proc.ProcDate!=DateTime.MinValue) {
				obj["recordedDate"]=FormatFhirDateTime(proc.ProcDate);
			}
			return obj.ToString();
		}

		private static string BuildProcedureJson(Procedure proc,string patientIhsId,string orgId,
			string encounterIhsId,ProcedureCode procCode,string practitionerIhsId,string practitionerName)
		{
			var obj=new JObject {
				["resourceType"]="Procedure",
				["status"]="completed",
				["subject"]=new JObject { ["reference"]="Patient/"+patientIhsId }
			};
			if(!string.IsNullOrEmpty(encounterIhsId)) {
				obj["encounter"]=new JObject { ["reference"]="Encounter/"+encounterIhsId };
			}
			if(procCode!=null) {
				obj["code"]=new JObject {
					["coding"]=new JArray(new JObject {
						["system"]="http://snomed.info/sct",
						["code"]=MapCdtToSnomedCode(procCode.ProcCode),
						["display"]=procCode.Descript
					}),
					["text"]=procCode.ProcCode+" – "+procCode.Descript
				};
			}
			if(proc!=null && proc.ProcDate!=DateTime.MinValue) {
				obj["performedDateTime"]=FormatFhirDateTime(proc.ProcDate);
			}
			var actor=!string.IsNullOrEmpty(practitionerIhsId)
				? new JObject { ["reference"]="Practitioner/"+practitionerIhsId }
				: new JObject { ["reference"]="Organization/"+orgId };
			if(!string.IsNullOrEmpty(practitionerIhsId) && !string.IsNullOrEmpty(practitionerName)) {
				actor["display"]=practitionerName;
			}
			obj["performer"]=new JArray(new JObject { ["actor"]=actor });
			return obj.ToString();
		}

		private static string MapCdtToSnomedCode(string cdtCode) {
			if(string.IsNullOrEmpty(cdtCode)) {
				return "225358003"; //dental examination
			}
			string code=cdtCode.ToUpper().Trim();
			if(code.StartsWith("D0")) return "225358003"; //diagnostic → dental examination
			if(code.StartsWith("D1")) return "410021001"; //preventive → dental prophylaxis
			if(code.StartsWith("D2")) return "234723009"; //restorative → restoration of tooth
			if(code.StartsWith("D3")) return "58834002";  //endodontic → root canal treatment
			if(code.StartsWith("D4")) return "52161003";  //periodontic → periodontal procedure
			if(code.StartsWith("D7")) return "53174009";  //oral surgery → tooth extraction
			return "225358003";
		}

		private static string BuildObservationJson(long localId,string patientIhsId,string orgId,string encounterIhsId) {
			Vitalsign vs=localId>0 ? Vitalsigns.GetOne(localId) : null;
			var components=new JArray();
			if(vs!=null) {
				//Helianz stores Height in inches and Weight in lbs (see Vitalsigns.CalcBMI). Convert to SI units for SATUSEHAT.
				if(vs.Height>0) {
					double heightCm=Math.Round(vs.Height*2.54,1);
					components.Add(BuildVsComponent("8302-2","Body height",heightCm,"cm","cm"));
				}
				if(vs.Weight>0) {
					double weightKg=Math.Round(vs.Weight*0.45359237,1);
					components.Add(BuildVsComponent("29463-7","Body weight",weightKg,"kg","kg"));
				}
				if(vs.BpSystolic>0) {
					components.Add(BuildVsComponent("8480-6","Systolic blood pressure",vs.BpSystolic,"mm[Hg]","mmHg"));
				}
				if(vs.BpDiastolic>0) {
					components.Add(BuildVsComponent("8462-4","Diastolic blood pressure",vs.BpDiastolic,"mm[Hg]","mmHg"));
				}
				if(vs.Pulse>0) {
					components.Add(BuildVsComponent("8867-4","Heart rate",vs.Pulse,"/min","/min"));
				}
			}
			var obj=new JObject {
				["resourceType"]="Observation",
				["status"]="final",
				["category"]=new JArray(new JObject {
					["coding"]=new JArray(new JObject {
						["system"]="http://terminology.hl7.org/CodeSystem/observation-category",
						["code"]="vital-signs",
						["display"]="Vital Signs"
					})
				}),
				["code"]=new JObject {
					["coding"]=new JArray(new JObject {
						["system"]="http://loinc.org",
						["code"]="85353-1",
						["display"]="Vital signs, weight, height, head circumference, oxygen saturation and BMI panel"
					})
				},
				["subject"]=new JObject { ["reference"]="Patient/"+patientIhsId },
				["performer"]=new JArray(new JObject { ["reference"]="Organization/"+orgId })
			};
			if(!string.IsNullOrEmpty(encounterIhsId)) {
				obj["encounter"]=new JObject { ["reference"]="Encounter/"+encounterIhsId };
			}
			if(vs!=null) {
				obj["effectiveDateTime"]=FormatFhirDateTime(vs.DateTaken);
			}
			if(components.Count>0) {
				obj["component"]=components;
			}
			return obj.ToString();
		}

		private static JObject BuildVsComponent(string loincCode,string display,double value,string ucumUnit,string unitDisplay) {
			return new JObject {
				["code"]=new JObject {
					["coding"]=new JArray(new JObject {
						["system"]="http://loinc.org",
						["code"]=loincCode,
						["display"]=display
					})
				},
				["valueQuantity"]=new JObject {
					["value"]=value,
					["unit"]=unitDisplay,
					["system"]="http://unitsofmeasure.org",
					["code"]=ucumUnit
				}
			};
		}

		private static string MapAppointmentStatusToEncounterStatus(ApptStatus aptStatus) {
			switch(aptStatus) {
				case ApptStatus.Complete:    return "finished";
				case ApptStatus.Broken:      return "cancelled";
				case ApptStatus.PtNote:      return "planned";
				default:                     return "in-progress";
			}
		}

		#endregion FHIR JSON Builders
	}
}
