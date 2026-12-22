using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;

namespace HelianzBusiness {
	///<summary>Data access layer for satusehatconfig table.
	///Supports multi-branch (one config row per ClinicNum) and keeps ClientSecret encrypted at rest and masked over Middle-Tier.</summary>
	public class SatuSehatConfigs {
		private const string SECRET_PREFIX="enc:";
		private static bool _tablesVerified=false;

		#region Schema Safety Net

		///<summary>Creates satusehatconfig and satusehatstatus if missing, and adds any columns introduced after To24_3_46
		///(ClinicNum, LocationId, SyncLockHost, SyncLockAt). Safe to call repeatedly; runs once per process lifetime.</summary>
		public static void EnsureTables() {
			if(_tablesVerified) {
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod());
				_tablesVerified=true;
				return;
			}
			Db.NonQ(@"CREATE TABLE IF NOT EXISTS satusehatconfig (
				SatuSehatConfigNum bigint NOT NULL auto_increment PRIMARY KEY,
				ClinicNum bigint NOT NULL DEFAULT 0,
				ClientId varchar(255) NOT NULL DEFAULT '',
				ClientSecret varchar(512) NOT NULL DEFAULT '',
				OrganizationId varchar(64) NOT NULL DEFAULT '',
				Environment varchar(64) NOT NULL DEFAULT 'Staging',
				AccessToken text NOT NULL,
				TokenExpiresAt datetime NOT NULL DEFAULT '0001-01-01 00:00:00',
				IsEnabled tinyint(1) NOT NULL DEFAULT 0,
				Note text NOT NULL,
				LocationId varchar(128) NOT NULL DEFAULT '',
				SyncLockHost varchar(128) NOT NULL DEFAULT '',
				SyncLockAt datetime NOT NULL DEFAULT '0001-01-01 00:00:00',
				UNIQUE KEY uniq_satusehatconfig_clinic (ClinicNum)
			) DEFAULT CHARSET=utf8mb4");
			EnsureColumn("satusehatconfig","ClinicNum","bigint NOT NULL DEFAULT 0");
			EnsureColumn("satusehatconfig","LocationId","varchar(128) NOT NULL DEFAULT ''");
			EnsureColumn("satusehatconfig","SyncLockHost","varchar(128) NOT NULL DEFAULT ''");
			EnsureColumn("satusehatconfig","SyncLockAt","datetime NOT NULL DEFAULT '0001-01-01 00:00:00'");
			//Widen ClientSecret to safely hold CDT-encrypted values if table was created with varchar(255).
			EnsureClientSecretWidth();
			//Ensure unique index on ClinicNum (ignore if duplicates already exist; admin can clean up via UI).
			if(!IndexExists("satusehatconfig","uniq_satusehatconfig_clinic")) {
				try {
					Db.NonQ("ALTER TABLE satusehatconfig ADD UNIQUE KEY uniq_satusehatconfig_clinic (ClinicNum)");
				}
				catch { }
			}
			Db.NonQ(@"CREATE TABLE IF NOT EXISTS satusehatstatus (
				SatuSehatStatusNum bigint NOT NULL auto_increment PRIMARY KEY,
				ClinicNum bigint NOT NULL DEFAULT 0,
				PatNum bigint NOT NULL DEFAULT 0,
				ResourceType varchar(64) NOT NULL DEFAULT 'Patient',
				LocalResourceId bigint NOT NULL DEFAULT 0,
				IhsId varchar(128) NOT NULL DEFAULT '',
				SyncStatus varchar(64) NOT NULL DEFAULT 'Pending',
				LastSyncAt datetime NOT NULL DEFAULT '0001-01-01 00:00:00',
				ErrorMessage text NOT NULL,
				RetryCount smallint NOT NULL DEFAULT 0,
				DateTimeInsert datetime NOT NULL DEFAULT '0001-01-01 00:00:00',
				KEY idx_satusehatstatus_clinic_status (ClinicNum, SyncStatus)
			) DEFAULT CHARSET=utf8mb4");
			EnsureColumn("satusehatstatus","ClinicNum","bigint NOT NULL DEFAULT 0");
			if(!IndexExists("satusehatstatus","idx_satusehatstatus_clinic_status")) {
				try {
					Db.NonQ("ALTER TABLE satusehatstatus ADD KEY idx_satusehatstatus_clinic_status (ClinicNum, SyncStatus)");
				}
				catch { }
			}
			_tablesVerified=true;
		}

		private static void EnsureColumn(string tableName,string columnName,string definition) {
			Meth.NoCheckMiddleTierRole();
			string countCmd="SELECT COUNT(*) FROM information_schema.COLUMNS "
				+"WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='"+POut.String(tableName)+"' AND COLUMN_NAME='"+POut.String(columnName)+"'";
			if(Db.GetScalar(countCmd)=="0") {
				Db.NonQ("ALTER TABLE `"+tableName+"` ADD COLUMN `"+columnName+"` "+definition);
			}
		}

		private static void EnsureClientSecretWidth() {
			Meth.NoCheckMiddleTierRole();
			string cmd="SELECT CHARACTER_MAXIMUM_LENGTH FROM information_schema.COLUMNS "
				+"WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='satusehatconfig' AND COLUMN_NAME='ClientSecret'";
			string lenStr=Db.GetScalar(cmd);
			int len=PIn.Int(lenStr);
			if(len>0 && len<512) {
				Db.NonQ("ALTER TABLE satusehatconfig MODIFY COLUMN ClientSecret varchar(512) NOT NULL DEFAULT ''");
			}
		}

		private static bool IndexExists(string tableName,string indexName) {
			Meth.NoCheckMiddleTierRole();
			string cmd="SELECT COUNT(*) FROM information_schema.STATISTICS "
				+"WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='"+POut.String(tableName)+"' AND INDEX_NAME='"+POut.String(indexName)+"'";
			return Db.GetScalar(cmd)!="0";
		}

		#endregion Schema Safety Net

		#region Secret Encryption & Masking

		///<summary>Encrypts a plaintext ClientSecret using CDT.Class1 with "enc:" prefix.</summary>
		public static string EncryptSecret(string plainSecret) {
			Meth.NoCheckMiddleTierRole();
			if(string.IsNullOrEmpty(plainSecret)) {
				return "";
			}
			if(plainSecret.StartsWith(SECRET_PREFIX)) {
				return plainSecret;
			}
			string encrypted;
			if(CDT.Class1.Encrypt(plainSecret,out encrypted) && !string.IsNullOrEmpty(encrypted)) {
				return SECRET_PREFIX+encrypted;
			}
			return plainSecret;
		}

		///<summary>Decrypts a stored ClientSecret. Legacy plaintext values without "enc:" prefix are returned as-is.</summary>
		public static string DecryptSecret(string storedSecret) {
			Meth.NoCheckMiddleTierRole();
			if(string.IsNullOrEmpty(storedSecret)) {
				return "";
			}
			if(!storedSecret.StartsWith(SECRET_PREFIX)) {
				return storedSecret;
			}
			string cipher=storedSecret.Substring(SECRET_PREFIX.Length);
			string decrypted;
			if(CDT.Class1.Decrypt(cipher,out decrypted)) {
				return decrypted;
			}
			return "";
		}

		///<summary>Clears sensitive fields before sending a config object to Middle-Tier clients.</summary>
		private static SatuSehatConfig Mask(SatuSehatConfig config) {
			Meth.NoCheckMiddleTierRole();
			if(config==null) {
				return null;
			}
			SatuSehatConfig copy=config.Copy();
			copy.ClientSecret="";
			copy.AccessToken="";
			return copy;
		}

		#endregion Secret Encryption & Masking

		#region Get Methods

		///<summary>Returns the first SatuSehatConfig row (masked when called via Middle-Tier), or null if none exists.</summary>
		public static SatuSehatConfig GetOne() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<SatuSehatConfig>(MethodBase.GetCurrentMethod());
			}
			EnsureTables();
			string command="SELECT * FROM satusehatconfig ORDER BY ClinicNum ASC LIMIT 1";
			SatuSehatConfig config=Crud.SatuSehatConfigCrud.SelectOne(command);
			return RemotingClient.MiddleTierRole==MiddleTierRole.ServerMT ? Mask(config) : config;
		}

		///<summary>Returns the SatuSehatConfig for the given clinic (masked for UI/Middle-Tier clients), or null if not configured.</summary>
		public static SatuSehatConfig GetForClinic(long clinicNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<SatuSehatConfig>(MethodBase.GetCurrentMethod(),clinicNum);
			}
			EnsureTables();
			string command="SELECT * FROM satusehatconfig WHERE ClinicNum="+POut.Long(clinicNum)+" LIMIT 1";
			return Mask(Crud.SatuSehatConfigCrud.SelectOne(command));
		}

		///<summary>Server-side only: returns the SatuSehatConfig for the given clinic with decrypted ClientSecret.</summary>
		internal static SatuSehatConfig GetForClinicInternal(long clinicNum) {
			Meth.NoCheckMiddleTierRole();
			EnsureTables();
			string command="SELECT * FROM satusehatconfig WHERE ClinicNum="+POut.Long(clinicNum)+" LIMIT 1";
			SatuSehatConfig config=Crud.SatuSehatConfigCrud.SelectOne(command);
			if(config!=null) {
				config.ClientSecret=DecryptSecret(config.ClientSecret);
			}
			return config;
		}

		///<summary>Returns true if the given clinic has a saved ClientSecret (without revealing it).</summary>
		public static bool HasClientSecret(long clinicNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),clinicNum);
			}
			EnsureTables();
			string command="SELECT ClientSecret FROM satusehatconfig WHERE ClinicNum="+POut.Long(clinicNum)+" LIMIT 1";
			string val=Db.GetScalar(command);
			return !string.IsNullOrEmpty(val);
		}

		///<summary>Returns true if at least one clinic has SatuSehat integration enabled.</summary>
		public static bool HasAnyEnabled() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod());
			}
			EnsureTables();
			string command="SELECT COUNT(*) FROM satusehatconfig WHERE IsEnabled=1";
			return Db.GetScalar(command)!="0";
		}

		///<summary>Returns all SatuSehatConfig rows (masked for Middle-Tier clients).</summary>
		public static List<SatuSehatConfig> GetAll() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<SatuSehatConfig>>(MethodBase.GetCurrentMethod());
			}
			EnsureTables();
			string command="SELECT * FROM satusehatconfig ORDER BY ClinicNum ASC";
			List<SatuSehatConfig> list=Crud.SatuSehatConfigCrud.SelectMany(command);
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ServerMT) {
				return list.ConvertAll(Mask);
			}
			return list;
		}

		///<summary>Server-side only: returns all enabled SatuSehatConfig rows with decrypted ClientSecret.</summary>
		internal static List<SatuSehatConfig> GetAllEnabledInternal() {
			Meth.NoCheckMiddleTierRole();
			EnsureTables();
			string command="SELECT * FROM satusehatconfig WHERE IsEnabled=1 ORDER BY ClinicNum ASC";
			List<SatuSehatConfig> list=Crud.SatuSehatConfigCrud.SelectMany(command);
			for(int i=0;i<list.Count;i++) {
				list[i].ClientSecret=DecryptSecret(list[i].ClientSecret);
			}
			return list;
		}

		#endregion Get Methods

		#region Insert / Update / Delete

		///<summary>Inserts a new SatuSehatConfig row (encrypting ClientSecret).</summary>
		public static long Insert(SatuSehatConfig satuSehatConfig) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				satuSehatConfig.SatuSehatConfigNum=Meth.GetLong(MethodBase.GetCurrentMethod(),satuSehatConfig);
				return satuSehatConfig.SatuSehatConfigNum;
			}
			EnsureTables();
			SatuSehatConfig toSave=satuSehatConfig.Copy();
			toSave.ClientSecret=EncryptSecret(toSave.ClientSecret);
			return Crud.SatuSehatConfigCrud.Insert(toSave);
		}

		///<summary>Updates an existing SatuSehatConfig row using old/new comparison.</summary>
		public static void Update(SatuSehatConfig satuSehatConfig,SatuSehatConfig satuSehatConfigOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),satuSehatConfig,satuSehatConfigOld);
				return;
			}
			EnsureTables();
			SatuSehatConfig toSave=satuSehatConfig.Copy();
			toSave.ClientSecret=EncryptSecret(toSave.ClientSecret);
			Crud.SatuSehatConfigCrud.Update(toSave,satuSehatConfigOld);
		}

		///<summary>Saves setup form values for a clinic without ever exposing the stored secret to clients.
		///If <paramref name="newClientSecret"/> is blank and the clinic already has a saved row, the existing encrypted secret is preserved.
		///Clears cached access token when ClientId, ClientSecret, OrganizationId, or Environment changes.</summary>
		public static long SaveFromSetup(SatuSehatConfig config,string newClientSecret) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetLong(MethodBase.GetCurrentMethod(),config,newClientSecret);
			}
			EnsureTables();
			string existingCmd="SELECT * FROM satusehatconfig WHERE ClinicNum="+POut.Long(config.ClinicNum)+" LIMIT 1";
			SatuSehatConfig existing=Crud.SatuSehatConfigCrud.SelectOne(existingCmd);
			if(existing==null) {
				if(string.IsNullOrWhiteSpace(newClientSecret)) {
					throw new ApplicationException("Client Secret is required for a new clinic configuration.");
				}
				SatuSehatConfig toInsert=config.Copy();
				toInsert.ClientSecret=EncryptSecret(newClientSecret.Trim());
				toInsert.AccessToken="";
				toInsert.TokenExpiresAt=DateTime.MinValue;
				toInsert.SyncLockHost="";
				toInsert.SyncLockAt=DateTime.MinValue;
				return Crud.SatuSehatConfigCrud.Insert(toInsert);
			}
			SatuSehatConfig old=existing.Copy();
			existing.ClientId=config.ClientId;
			existing.OrganizationId=config.OrganizationId;
			existing.LocationId=config.LocationId;
			existing.Environment=config.Environment;
			existing.IsEnabled=config.IsEnabled;
			existing.Note=config.Note;
			bool secretChanged=!string.IsNullOrWhiteSpace(newClientSecret);
			if(secretChanged) {
				existing.ClientSecret=EncryptSecret(newClientSecret.Trim());
			}
			//Clear cached token if credentials or environment changed.
			if(secretChanged
				|| existing.ClientId!=old.ClientId
				|| existing.OrganizationId!=old.OrganizationId
				|| existing.Environment!=old.Environment)
			{
				existing.AccessToken="";
				existing.TokenExpiresAt=DateTime.MinValue;
			}
			Crud.SatuSehatConfigCrud.Update(existing,old);
			return existing.SatuSehatConfigNum;
		}

		///<summary>Clears the cached access token and expiry so the next sync call will re-authenticate.</summary>
		public static void ClearToken(long satuSehatConfigNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),satuSehatConfigNum);
				return;
			}
			string command="UPDATE satusehatconfig SET AccessToken='', TokenExpiresAt="+POut.DateT(DateTime.MinValue)+" "
				+"WHERE SatuSehatConfigNum="+POut.Long(satuSehatConfigNum);
			Db.NonQ(command);
		}

		///<summary>Saves a refreshed access token and its expiry time (UTC) back to the config row.</summary>
		public static void UpdateToken(long satuSehatConfigNum,string accessToken,DateTime tokenExpiresAtUtc) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),satuSehatConfigNum,accessToken,tokenExpiresAtUtc);
				return;
			}
			string command="UPDATE satusehatconfig SET "
				+"AccessToken='"+POut.String(accessToken)+"', "
				+"TokenExpiresAt="+POut.DateT(tokenExpiresAtUtc)+" "
				+"WHERE SatuSehatConfigNum="+POut.Long(satuSehatConfigNum);
			Db.NonQ(command);
		}

		///<summary>Caches the resolved Location IHS ID back to the config row so subsequent syncs skip the API lookup.</summary>
		public static void UpdateLocationId(long satuSehatConfigNum,string locationId) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),satuSehatConfigNum,locationId);
				return;
			}
			string command="UPDATE satusehatconfig SET "
				+"LocationId='"+POut.String(locationId)+"' "
				+"WHERE SatuSehatConfigNum="+POut.Long(satuSehatConfigNum);
			Db.NonQ(command);
		}

		///<summary>Deletes a SatuSehatConfig row by primary key.</summary>
		public static void Delete(long satuSehatConfigNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),satuSehatConfigNum);
				return;
			}
			Crud.SatuSehatConfigCrud.Delete(satuSehatConfigNum);
		}

		#endregion Insert / Update / Delete

		#region Sync Lock

		///<summary>Tries to atomically acquire the auto-sync lock for the given config row using UTC timestamps.
		///Returns true if this host now holds the lock; false if another host holds a fresh lock.
		///A lock older than 10 minutes is treated as stale and can be reclaimed.</summary>
		public static bool TryAcquireSyncLock(long satuSehatConfigNum,string hostName) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),satuSehatConfigNum,hostName);
			}
			string command="UPDATE satusehatconfig SET "
				+"SyncLockHost='"+POut.String(hostName)+"', "
				+"SyncLockAt=UTC_TIMESTAMP() "
				+"WHERE SatuSehatConfigNum="+POut.Long(satuSehatConfigNum)+" "
				+"AND (SyncLockHost='' OR SyncLockAt < DATE_SUB(UTC_TIMESTAMP(), INTERVAL 10 MINUTE))";
			long rowsAffected=Db.NonQ(command);
			return rowsAffected>0;
		}

		///<summary>Releases the auto-sync lock so subsequent runs can acquire it.</summary>
		public static void ReleaseSyncLock(long satuSehatConfigNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),satuSehatConfigNum);
				return;
			}
			string command="UPDATE satusehatconfig SET SyncLockHost='', SyncLockAt="+POut.DateT(DateTime.MinValue)+" "
				+"WHERE SatuSehatConfigNum="+POut.Long(satuSehatConfigNum);
			Db.NonQ(command);
		}

		#endregion Sync Lock
	}

	///<summary>Summary counts of sync queue rows by status. Returned by SatuSehatStatuses.GetSyncStats().</summary>
	[Serializable]
	public class SatuSehatSyncStats {
		public int Pending;
		public int Synced;
		public int Failed;
		public int Skipped;
	}
}
