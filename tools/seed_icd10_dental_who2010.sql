-- =============================================================================
-- WHO ICD-10 (2010) Dental & Oral Health Master Subset for SATUSEHAT (HL7 FHIR)
-- System URL: http://hl7.org/fhir/sid/icd-10
-- Coverage:
--   - Complete Chapter XI Dental/Oral block K00-K14 (headers + leaf codes)
--   - Common dental-related injury, prophylaxis, orthodontic, prosthetic,
--     infection & neuropathic codes (S00-S03, Z01.2, Z46.3-4, B00.2, B37.0,
--     G50.0, J01.0, L02.0, L03.2, R68.2, T85.7, Z96.5, Z97.2)
--
-- Idempotent: skips any Icd10Code that already exists.
-- Target: Run on DEV database (helianz_dev) first. Do NOT run on live without approval.
-- =============================================================================

CREATE TEMPORARY TABLE IF NOT EXISTS tmp_icd10_dental (
  Icd10Code varchar(20) NOT NULL PRIMARY KEY,
  Description varchar(255) NOT NULL,
  IsCode char(1) NOT NULL
) ENGINE=Memory DEFAULT CHARSET=utf8mb4;

TRUNCATE TABLE tmp_icd10_dental;

INSERT INTO tmp_icd10_dental (Icd10Code, Description, IsCode) VALUES
-- K00: Disorders of tooth development and eruption
('K00',   'Disorders of tooth development and eruption', '0'),
('K00.0', 'Anodontia', '1'),
('K00.1', 'Supernumerary teeth', '1'),
('K00.2', 'Abnormalities of size and form of teeth', '1'),
('K00.3', 'Mottled teeth', '1'),
('K00.4', 'Disturbances in tooth formation', '1'),
('K00.5', 'Hereditary disturbances in tooth structure, not elsewhere classified', '1'),
('K00.6', 'Disturbances in tooth eruption', '1'),
('K00.7', 'Teething syndrome', '1'),
('K00.8', 'Other disorders of tooth development', '1'),
('K00.9', 'Disorder of tooth development, unspecified', '1'),

-- K01: Embedded and impacted teeth
('K01',   'Embedded and impacted teeth', '0'),
('K01.0', 'Embedded teeth', '1'),
('K01.1', 'Impacted teeth', '1'),

-- K02: Dental caries
('K02',   'Dental caries', '0'),
('K02.0', 'Caries limited to enamel', '1'),
('K02.1', 'Caries of dentine', '1'),
('K02.2', 'Caries of cementum', '1'),
('K02.3', 'Arrested dental caries', '1'),
('K02.4', 'Odontoclasia', '1'),
('K02.5', 'Caries with pulp exposure', '1'),
('K02.8', 'Other dental caries', '1'),
('K02.9', 'Dental caries, unspecified', '1'),

-- K03: Other diseases of hard tissues of teeth
('K03',   'Other diseases of hard tissues of teeth', '0'),
('K03.0', 'Excessive attrition of teeth', '1'),
('K03.1', 'Abrasion of teeth', '1'),
('K03.2', 'Erosion of teeth', '1'),
('K03.3', 'Pathological resorption of teeth', '1'),
('K03.4', 'Hypercementosis', '1'),
('K03.5', 'Ankylosis of teeth', '1'),
('K03.6', 'Deposits [accretions] on teeth', '1'),
('K03.7', 'Posteruptive colour changes of dental hard tissues', '1'),
('K03.8', 'Other specified diseases of hard tissues of teeth', '1'),
('K03.9', 'Disease of hard tissues of teeth, unspecified', '1'),

-- K04: Diseases of pulp and periapical tissues
('K04',   'Diseases of pulp and periapical tissues', '0'),
('K04.0', 'Pulpitis', '1'),
('K04.1', 'Necrosis of pulp', '1'),
('K04.2', 'Pulp degeneration', '1'),
('K04.3', 'Abnormal hard tissue formation in pulp', '1'),
('K04.4', 'Acute apical periodontitis of pulpal origin', '1'),
('K04.5', 'Chronic apical periodontitis', '1'),
('K04.6', 'Periapical abscess with sinus', '1'),
('K04.7', 'Periapical abscess without sinus', '1'),
('K04.8', 'Radicular cyst', '1'),
('K04.9', 'Other and unspecified diseases of pulp and periapical tissues', '1'),

-- K05: Gingivitis and periodontal diseases
('K05',   'Gingivitis and periodontal diseases', '0'),
('K05.0', 'Acute gingivitis', '1'),
('K05.1', 'Chronic gingivitis', '1'),
('K05.2', 'Acute periodontitis', '1'),
('K05.3', 'Chronic periodontitis', '1'),
('K05.4', 'Periodontosis', '1'),
('K05.5', 'Other periodontal diseases', '1'),
('K05.6', 'Periodontal disease, unspecified', '1'),

-- K06: Other disorders of gingiva and edentulous alveolar ridge
('K06',   'Other disorders of gingiva and edentulous alveolar ridge', '0'),
('K06.0', 'Gingival recession', '1'),
('K06.1', 'Gingival enlargement', '1'),
('K06.2', 'Gingival and edentulous alveolar ridge lesions associated with trauma', '1'),
('K06.8', 'Other specified disorders of gingiva and edentulous alveolar ridge', '1'),
('K06.9', 'Disorder of gingiva and edentulous alveolar ridge, unspecified', '1'),

-- K07: Dentofacial anomalies [including malocclusion]
('K07',   'Dentofacial anomalies [including malocclusion]', '0'),
('K07.0', 'Major anomalies of jaw size', '1'),
('K07.1', 'Anomalies of jaw-cranial base relationship', '1'),
('K07.2', 'Anomalies of dental arch relationship', '1'),
('K07.3', 'Anomalies of tooth position', '1'),
('K07.4', 'Malocclusion, unspecified', '1'),
('K07.5', 'Dentofacial functional abnormalities', '1'),
('K07.6', 'Temporomandibular joint disorders', '1'),
('K07.8', 'Other dentofacial anomalies', '1'),
('K07.9', 'Dentofacial anomaly, unspecified', '1'),

-- K08: Other disorders of teeth and supporting structures
('K08',   'Other disorders of teeth and supporting structures', '0'),
('K08.0', 'Exfoliation of teeth due to systemic causes', '1'),
('K08.1', 'Loss of teeth due to accident, extraction or local periodontal disease', '1'),
('K08.2', 'Atrophy of edentulous alveolar ridge', '1'),
('K08.3', 'Retained dental root', '1'),
('K08.8', 'Other specified disorders of teeth and supporting structures', '1'),
('K08.9', 'Disorder of teeth and supporting structures, unspecified', '1'),

-- K09: Cysts of oral region, not elsewhere classified
('K09',   'Cysts of oral region, not elsewhere classified', '0'),
('K09.0', 'Developmental odontogenic cysts', '1'),
('K09.1', 'Developmental (nonodontogenic) cysts of oral region', '1'),
('K09.2', 'Other cysts of jaw', '1'),
('K09.8', 'Other cysts of oral region, not elsewhere classified', '1'),
('K09.9', 'Cyst of oral region, unspecified', '1'),

-- K10: Other diseases of jaws
('K10',   'Other diseases of jaws', '0'),
('K10.0', 'Developmental disorders of jaws', '1'),
('K10.1', 'Giant cell granuloma, central', '1'),
('K10.2', 'Inflammatory conditions of jaws', '1'),
('K10.3', 'Alveolitis of jaws', '1'),
('K10.8', 'Other specified diseases of jaws', '1'),
('K10.9', 'Disease of jaws, unspecified', '1'),

-- K11: Diseases of salivary glands
('K11',   'Diseases of salivary glands', '0'),
('K11.0', 'Atrophy of salivary gland', '1'),
('K11.1', 'Hypertrophy of salivary gland', '1'),
('K11.2', 'Sialoadenitis', '1'),
('K11.3', 'Abscess of salivary gland', '1'),
('K11.4', 'Fistula of salivary gland', '1'),
('K11.5', 'Sialolithiasis', '1'),
('K11.6', 'Mucocele of salivary gland', '1'),
('K11.7', 'Disturbances of salivary secretion', '1'),
('K11.8', 'Other diseases of salivary glands', '1'),
('K11.9', 'Disease of salivary gland, unspecified', '1'),

-- K12: Stomatitis and related lesions
('K12',   'Stomatitis and related lesions', '0'),
('K12.0', 'Recurrent oral aphthae', '1'),
('K12.1', 'Other forms of stomatitis', '1'),
('K12.2', 'Cellulitis and abscess of mouth', '1'),
('K12.3', 'Oral mucositis (ulcerative)', '1'),

-- K13: Other diseases of lip and oral mucosa
('K13',   'Other diseases of lip and oral mucosa', '0'),
('K13.0', 'Diseases of lips', '1'),
('K13.1', 'Cheek and lip biting', '1'),
('K13.2', 'Leukoplakia and other disturbances of oral epithelium, including tongue', '1'),
('K13.3', 'Hairy leukoplakia', '1'),
('K13.4', 'Granuloma and granuloma-like lesions of oral mucosa', '1'),
('K13.5', 'Oral submucous fibrosis', '1'),
('K13.6', 'Irritative hyperplasia of oral mucosa', '1'),
('K13.7', 'Other and unspecified lesions of oral mucosa', '1'),

-- K14: Diseases of tongue
('K14',   'Diseases of tongue', '0'),
('K14.0', 'Glossitis', '1'),
('K14.1', 'Geographic tongue', '1'),
('K14.2', 'Median rhomboid glossitis', '1'),
('K14.3', 'Hypertrophy of tongue papillae', '1'),
('K14.4', 'Atrophy of tongue papillae', '1'),
('K14.5', 'Plicated tongue', '1'),
('K14.6', 'Glossodynia', '1'),
('K14.8', 'Other diseases of tongue', '1'),
('K14.9', 'Disease of tongue, unspecified', '1'),

-- Common dental-related WHO ICD-10 codes outside K00-K14
('B00.2', 'Herpesviral gingivostomatitis and pharyngotonsillitis', '1'),
('B37.0', 'Candidal stomatitis', '1'),
('G50.0', 'Trigeminal neuralgia', '1'),
('J01.0', 'Acute maxillary sinusitis', '1'),
('L02.0', 'Cutaneous abscess, furuncle and carbuncle of face', '1'),
('L03.2', 'Cellulitis of face', '1'),
('R68.2', 'Dry mouth, unspecified', '1'),
('S00.5', 'Superficial injury of lip and oral cavity', '1'),
('S01.5', 'Open wound of lip and oral cavity', '1'),
('S02.4', 'Fracture of malar and maxillary bones', '1'),
('S02.5', 'Fracture of tooth', '1'),
('S02.6', 'Fracture of mandible', '1'),
('S03.0', 'Dislocation of jaw', '1'),
('S03.2', 'Dislocation of tooth', '1'),
('T85.7', 'Infection and inflammatory reaction due to other internal prosthetic devices, implants and grafts', '1'),
('Z01.2', 'Dental examination', '1'),
('Z29.8', 'Other specified prophylactic measures', '1'),
('Z46.3', 'Fitting and adjustment of dental prosthetic device', '1'),
('Z46.4', 'Fitting and adjustment of orthodontic device', '1'),
('Z96.5', 'Presence of tooth-root and mandibular implants', '1'),
('Z97.2', 'Presence of dental prosthetic device (complete)(partial)', '1');

INSERT INTO icd10 (Icd10Code, Description, IsCode)
SELECT t.Icd10Code, t.Description, t.IsCode
FROM tmp_icd10_dental t
LEFT JOIN icd10 i ON i.Icd10Code = t.Icd10Code
WHERE i.Icd10Code IS NULL
ORDER BY t.Icd10Code;

DROP TEMPORARY TABLE IF EXISTS tmp_icd10_dental;

-- Default diagnosis coding version to ICD-10 for new/completed procedures
UPDATE preference SET ValueString = '10' WHERE PrefName = 'DxIcdVersion';

-- Record imported ICD-10 version metadata
UPDATE codesystem
SET VersionCur = 'WHO-2010-Dental',
    Note = 'WHO ICD-10 2010 Dental & Oral subset (K00-K14 + common dental codes) for SATUSEHAT HL7 FHIR'
WHERE CodeSystemName = 'ICD10CM';
