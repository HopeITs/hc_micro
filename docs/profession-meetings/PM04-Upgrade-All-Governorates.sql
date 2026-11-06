-- Reusable import for any governorate using the supported profession-meeting schema.
-- Select the intended database in phpMyAdmin BEFORE importing this file.
-- Applies ONLY to that selected database; never loops over governorates.
-- Back up that database and stop meeting writes before importing.
SET @profession_meeting_upgrade_database = DATABASE();

-- Run only after a verified backup, in a maintenance window with meeting writes stopped.
-- Select the intended database and set @profession_meeting_upgrade_database explicitly.
-- MySQL DDL implicitly commits. This is not a transactionally reversible migration.
SET NAMES utf8mb4;
DELIMITER $$
DROP PROCEDURE IF EXISTS pm04_upgrade_profession_meetings$$
CREATE PROCEDURE pm04_upgrade_profession_meetings()
BEGIN
    DECLARE v_question_id INT;
    DECLARE completed INT DEFAULT 0;
    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    IF DATABASE() IS NULL OR @profession_meeting_upgrade_database IS NULL
       OR BINARY DATABASE() <> BINARY @profession_meeting_upgrade_database THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'PM04: explicit target database confirmation required';
    END IF;
    IF (SELECT COUNT(*) FROM information_schema.TABLES
        WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME IN
        ('profession_meeting','profession_question','profession_option',
         'profession_meeting_answer','profession_meeting_option_answer',
         'profession_meeting_participant','profession_meeting_minute',
         'profession_meeting_season','career','user')) <> 10 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'PM04: required baseline tables are missing';
    END IF;
    IF NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
        WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='profession_meeting_season'
        AND COLUMN_NAME='Season_Count') THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'PM04: incompatible baseline; Season_Count missing';
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
        WHERE TABLE_SCHEMA=DATABASE() AND
        ((TABLE_NAME='profession_meeting' AND COLUMN_NAME='Created_By_UserID') OR
         (TABLE_NAME='profession_meeting_participant' AND COLUMN_NAME='List_Type'))
        AND IS_NULLABLE='NO' AND COLUMN_DEFAULT IS NULL) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'PM04: required legacy columns need a reviewed compatibility mapping';
    END IF;
    IF (SELECT COUNT(*) FROM profession_question WHERE Number='1') <> 1 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'PM04: question 1 must exist exactly once';
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE()
        AND TABLE_NAME='profession_meeting' AND COLUMN_NAME='Record_State'
        AND (COLUMN_TYPE<>'enum(''Draft'',''Finalized'')' OR IS_NULLABLE<>'NO')) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'PM04: incompatible existing Record_State definition';
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE()
        AND TABLE_NAME='profession_meeting_career') AND
        (SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE()
        AND TABLE_NAME='profession_meeting_career' AND COLUMN_NAME IN ('Meeting_ID','Career_ID'))<>2 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'PM04: incompatible existing career junction';
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE()
        AND TABLE_NAME='profession_meeting_attachment') AND
        (SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE()
        AND TABLE_NAME='profession_meeting_attachment' AND COLUMN_NAME IN
        ('ID','Meeting_ID','Original_Name','Stored_Name','File_Extension','Uploaded_By_UserID','Uploaded_At'))<>7 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'PM04: incompatible existing attachment metadata';
    END IF;
    SELECT ID INTO v_question_id FROM profession_question WHERE Number='1';
    IF EXISTS (SELECT 1 FROM profession_option WHERE Question_ID=v_question_id AND
        ((Sort_Order=4 AND (Text_Ar<>'تخصص أكاديمي' OR Is_Other<>0 OR Has_Details<>0)) OR
         (Sort_Order=5 AND (Text_Ar<>'غير ذلك' OR Is_Other<>1 OR Has_Details<>1)) OR
         (Text_Ar='تخصص أكاديمي' AND Sort_Order<>4) OR
         (Text_Ar='غير ذلك' AND Sort_Order<>5))) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'PM04: question 1 option identity conflict';
    END IF;

    CREATE TABLE IF NOT EXISTS profession_meeting_migration (
        Version VARCHAR(40) NOT NULL PRIMARY KEY,
        Applied_At DATETIME NOT NULL
    ) ENGINE=InnoDB;
    SELECT COUNT(*) INTO completed FROM profession_meeting_migration
        WHERE Version='PM04-20261105';

    IF NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE()
        AND TABLE_NAME='profession_meeting' AND COLUMN_NAME='Record_State') THEN
        ALTER TABLE profession_meeting ADD Record_State ENUM('Draft','Finalized')
            NOT NULL DEFAULT 'Finalized', ADD INDEX idx_profession_meeting_state_date (Record_State, MeetingDate);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE()
        AND TABLE_NAME='profession_meeting' AND COLUMN_NAME='Minutes_Notes') THEN
        ALTER TABLE profession_meeting ADD Minutes_Notes TEXT NULL;
    END IF;
    -- Null means unknown/not entered; do not synthesize answer rows for an empty draft.
    ALTER TABLE profession_meeting
        MODIFY Career_ID INT NULL,
        MODIFY MeetingDate DATE NULL,
        MODIFY InvitedCount SMALLINT NULL DEFAULT NULL,
        MODIFY AttendanceCount SMALLINT NULL DEFAULT NULL,
        MODIFY AbsenceCount SMALLINT NULL DEFAULT NULL;

    CREATE TABLE IF NOT EXISTS profession_meeting_career (
        Meeting_ID INT NOT NULL,
        Career_ID INT NOT NULL,
        PRIMARY KEY (Meeting_ID, Career_ID),
        KEY idx_profession_meeting_career_lookup (Career_ID, Meeting_ID),
        CONSTRAINT fk_pm_career_meeting FOREIGN KEY (Meeting_ID)
            REFERENCES profession_meeting(ID) ON DELETE CASCADE,
        CONSTRAINT fk_pm_career_career FOREIGN KEY (Career_ID) REFERENCES career(ID)
    ) ENGINE=InnoDB;

    CREATE TABLE IF NOT EXISTS profession_meeting_attachment (
        ID INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
        Meeting_ID INT NOT NULL,
        Original_Name VARCHAR(255) NOT NULL,
        Stored_Name VARCHAR(255) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
        File_Extension ENUM('doc','docx','pdf') NOT NULL,
        Uploaded_By_UserID INT NOT NULL,
        Uploaded_At DATETIME NOT NULL,
        UNIQUE KEY uq_pm_attachment_stored_name (Stored_Name),
        KEY idx_pm_attachment_meeting (Meeting_ID),
        CONSTRAINT chk_pm_attachment_extension CHECK (File_Extension IN ('doc','docx','pdf')),
        CONSTRAINT fk_pm_attachment_meeting FOREIGN KEY (Meeting_ID)
            REFERENCES profession_meeting(ID) ON DELETE CASCADE,
        CONSTRAINT fk_pm_attachment_user FOREIGN KEY (Uploaded_By_UserID) REFERENCES user(UserID)
    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

    START TRANSACTION;
    IF completed=0 THEN
        INSERT INTO profession_meeting_career (Meeting_ID,Career_ID)
            SELECT m.ID,m.Career_ID FROM profession_meeting m
            WHERE m.Career_ID IS NOT NULL AND NOT EXISTS
                (SELECT 1 FROM profession_meeting_career c WHERE c.Meeting_ID=m.ID AND c.Career_ID=m.Career_ID);
    END IF;
    INSERT INTO profession_option (Question_ID,Text_Ar,Is_Other,Has_Details,Sort_Order)
        SELECT v_question_id,'تخصص أكاديمي',0,0,4 WHERE NOT EXISTS
        (SELECT 1 FROM profession_option WHERE Question_ID=v_question_id AND Sort_Order=4);
    INSERT INTO profession_option (Question_ID,Text_Ar,Is_Other,Has_Details,Sort_Order)
        SELECT v_question_id,'غير ذلك',1,1,5 WHERE NOT EXISTS
        (SELECT 1 FROM profession_option WHERE Question_ID=v_question_id AND Sort_Order=5);
    INSERT INTO profession_meeting_migration (Version,Applied_At)
        SELECT 'PM04-20261105',CURRENT_TIMESTAMP WHERE completed=0;
    COMMIT;
END$$
CALL pm04_upgrade_profession_meetings()$$
DROP PROCEDURE pm04_upgrade_profession_meetings$$

-- Recreate only migration-owned triggers; reruns require the same maintenance window.
DROP TRIGGER IF EXISTS pm04_prevent_finalized_downgrade$$
CREATE TRIGGER pm04_prevent_finalized_downgrade BEFORE UPDATE ON profession_meeting
FOR EACH ROW
BEGIN
    IF NEW.Record_State IS NULL OR NEW.Record_State NOT IN ('Draft','Finalized') THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Invalid profession meeting state';
    END IF;
    IF OLD.Record_State='Finalized' AND NEW.Record_State<>'Finalized' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'A finalized profession meeting cannot return to draft';
    END IF;
END$$
DROP TRIGGER IF EXISTS pm04_validate_state_insert$$
CREATE TRIGGER pm04_validate_state_insert BEFORE INSERT ON profession_meeting
FOR EACH ROW
BEGIN
    IF NEW.Record_State IS NULL OR NEW.Record_State NOT IN ('Draft','Finalized') THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Invalid profession meeting state';
    END IF;
END$$
DELIMITER ;
