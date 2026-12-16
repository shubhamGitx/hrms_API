-- =============================================================================
-- HRMS Employee Self Attendance & Officer Approval Workflow Migration
-- Idempotent PostgreSQL DDL + Menu Seed Script
-- =============================================================================

BEGIN;

CREATE SCHEMA IF NOT EXISTS attendance;

-- -----------------------------------------------------------------------------
-- 1. attendance.attendance_policy
-- -----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS attendance.attendance_policy (
    policy_id                  BIGSERIAL PRIMARY KEY,
    office_id                  BIGINT NULL, -- NULL = Global Organization Default
    max_backdated_days         INT NOT NULL DEFAULT 7 CHECK (max_backdated_days >= 0 AND max_backdated_days <= 365),
    allow_future_dates         BOOLEAN NOT NULL DEFAULT FALSE,
    allowed_statuses           VARCHAR(200) NOT NULL DEFAULT 'PRESENT,ABSENT,HALF_DAY,ON_DUTY',
    self_submission_enabled    BOOLEAN NOT NULL DEFAULT TRUE,
    officer_approval_required  BOOLEAN NOT NULL DEFAULT TRUE,
    allow_on_holidays          BOOLEAN NOT NULL DEFAULT FALSE,
    allow_on_weekly_offs       BOOLEAN NOT NULL DEFAULT FALSE,
    block_on_pending_leave     BOOLEAN NOT NULL DEFAULT TRUE,
    timezone_id                VARCHAR(100) NOT NULL DEFAULT 'Asia/Kolkata',
    is_active                  BOOLEAN NOT NULL DEFAULT TRUE,
    updated_by                 VARCHAR(100) NOT NULL DEFAULT 'SYSTEM',
    updated_at                 TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE UNIQUE INDEX IF NOT EXISTS uq_attendance_policy_global
    ON attendance.attendance_policy ((1))
    WHERE office_id IS NULL AND is_active = TRUE;

CREATE UNIQUE INDEX IF NOT EXISTS uq_attendance_policy_office
    ON attendance.attendance_policy (office_id)
    WHERE office_id IS NOT NULL AND is_active = TRUE;

INSERT INTO attendance.attendance_policy (
    office_id, max_backdated_days, allow_future_dates, allowed_statuses,
    self_submission_enabled, officer_approval_required, allow_on_holidays,
    allow_on_weekly_offs, block_on_pending_leave, timezone_id, is_active, updated_by
)
SELECT
    NULL, 7, FALSE, 'PRESENT,ABSENT,HALF_DAY,ON_DUTY',
    TRUE, TRUE, FALSE,
    FALSE, TRUE, 'Asia/Kolkata', TRUE, 'SYSTEM'
WHERE NOT EXISTS (
    SELECT 1 FROM attendance.attendance_policy WHERE office_id IS NULL AND is_active = TRUE
);

-- -----------------------------------------------------------------------------
-- 2. attendance.employee_attendance
-- -----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS attendance.employee_attendance (
    attendance_id           BIGSERIAL PRIMARY KEY,
    employee_id             BIGINT NOT NULL REFERENCES employee.employee_master(employee_id),
    attendance_date         DATE NOT NULL,
    attendance_status       VARCHAR(30) NOT NULL CHECK (
                                attendance_status IN ('PRESENT','ABSENT','HALF_DAY','ON_DUTY','LEAVE','HOLIDAY','WEEKLY_OFF')
                            ),
    submission_status       VARCHAR(20) NOT NULL DEFAULT 'PENDING' CHECK (
                                submission_status IN ('PENDING','APPROVED','REJECTED')
                            ),
    reporting_officer_id    BIGINT NOT NULL,
    reporting_officer_type  VARCHAR(20) NOT NULL DEFAULT 'GOVERNMENT' CHECK (
                                reporting_officer_type IN ('GOVERNMENT','CONTRACTUAL')
                            ),
    employee_remarks        TEXT NULL,
    officer_remarks         TEXT NULL,
    submitted_on            TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    approved_by             VARCHAR(100) NULL,
    approved_on             TIMESTAMPTZ NULL,
    created_by              VARCHAR(100) NOT NULL,
    created_on              TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_by              VARCHAR(100) NULL,
    updated_on              TIMESTAMPTZ NULL,
    resubmission_count      INT NOT NULL DEFAULT 0,
    CONSTRAINT uq_employee_attendance_emp_date UNIQUE (employee_id, attendance_date)
);

CREATE INDEX IF NOT EXISTS idx_emp_att_emp_date
    ON attendance.employee_attendance (employee_id, attendance_date DESC);

CREATE INDEX IF NOT EXISTS idx_emp_att_officer_status
    ON attendance.employee_attendance (reporting_officer_id, reporting_officer_type, submission_status, attendance_date DESC);

CREATE INDEX IF NOT EXISTS idx_emp_att_date
    ON attendance.employee_attendance (attendance_date);

CREATE INDEX IF NOT EXISTS idx_emp_att_sub_status
    ON attendance.employee_attendance (submission_status, submitted_on DESC);

-- -----------------------------------------------------------------------------
-- 3. attendance.attendance_action_log
-- -----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS attendance.attendance_action_log (
    action_id                   BIGSERIAL PRIMARY KEY,
    attendance_id               BIGINT NOT NULL REFERENCES attendance.employee_attendance(attendance_id) ON DELETE RESTRICT,
    employee_id                 BIGINT NOT NULL,
    action_performed_by         VARCHAR(100) NOT NULL,
    action_by_actor_id          BIGINT NULL,
    action_by_actor_type        VARCHAR(20) NULL,
    action_type                 VARCHAR(30) NOT NULL CHECK (
                                    action_type IN ('SUBMIT','RESUBMIT','APPROVE','REJECT','REOPEN','ADMIN_UPDATE')
                                ),
    previous_attendance_status  VARCHAR(30) NULL,
    new_attendance_status       VARCHAR(30) NULL,
    previous_submission_status  VARCHAR(20) NULL,
    new_submission_status       VARCHAR(20) NULL,
    remarks                     TEXT NULL,
    action_timestamp            TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_att_action_log_att_id
    ON attendance.attendance_action_log (attendance_id, action_timestamp DESC);

CREATE INDEX IF NOT EXISTS idx_att_action_log_emp_id
    ON attendance.attendance_action_log (employee_id, action_timestamp DESC);

-- -----------------------------------------------------------------------------
-- 4. Sidebar Menu & Role-Menu Mapping Integration (menu.menu_master)
-- -----------------------------------------------------------------------------

-- Repurpose existing employee attendance menus 15, 16, 17 with routes
UPDATE menu.menu_master
SET menu_name = CASE WHEN lang_code = 1 THEN 'My Attendance' ELSE 'मेरी उपस्थिति' END,
    route_url = '/dashboard/attendance/my-attendance',
    icon_class = 'bi-speedometer2',
    display_order = 1,
    is_active = TRUE,
    updated_date = CURRENT_TIMESTAMP
WHERE menu_id = 15;

UPDATE menu.menu_master
SET menu_name = CASE WHEN lang_code = 1 THEN 'Mark Attendance' ELSE 'उपस्थिति दर्ज करें' END,
    route_url = '/dashboard/attendance/mark-attendance',
    icon_class = 'bi-calendar-check',
    display_order = 2,
    is_active = TRUE,
    updated_date = CURRENT_TIMESTAMP
WHERE menu_id = 16;

UPDATE menu.menu_master
SET menu_name = CASE WHEN lang_code = 1 THEN 'Attendance History' ELSE 'उपस्थिति इतिहास' END,
    route_url = '/dashboard/attendance/history',
    icon_class = 'bi-clock-history',
    display_order = 3,
    is_active = TRUE,
    updated_date = CURRENT_TIMESTAMP
WHERE menu_id = 17;

-- Insert Officer & Admin Attendance Submenus (78, 79, 80, 81) if not present
INSERT INTO menu.menu_master (menu_id, menu_name, parent_id, route_url, icon_class, display_order, is_heading, is_active, created_date, lang_code)
SELECT 78, 'Attendance Approval', 14, '/dashboard/attendance/approval', 'bi-check2-square', 4, FALSE, TRUE, CURRENT_TIMESTAMP, 1
WHERE NOT EXISTS (SELECT 1 FROM menu.menu_master WHERE menu_id = 78 AND lang_code = 1);

INSERT INTO menu.menu_master (menu_id, menu_name, parent_id, route_url, icon_class, display_order, is_heading, is_active, created_date, lang_code)
SELECT 78, 'उपस्थिति अनुमोदन', 14, '/dashboard/attendance/approval', 'bi-check2-square', 4, FALSE, TRUE, CURRENT_TIMESTAMP, 2
WHERE NOT EXISTS (SELECT 1 FROM menu.menu_master WHERE menu_id = 78 AND lang_code = 2);

INSERT INTO menu.menu_master (menu_id, menu_name, parent_id, route_url, icon_class, display_order, is_heading, is_active, created_date, lang_code)
SELECT 79, 'Employee Attendance', 14, '/dashboard/attendance/employee-attendance', 'bi-people', 5, FALSE, TRUE, CURRENT_TIMESTAMP, 1
WHERE NOT EXISTS (SELECT 1 FROM menu.menu_master WHERE menu_id = 79 AND lang_code = 1);

INSERT INTO menu.menu_master (menu_id, menu_name, parent_id, route_url, icon_class, display_order, is_heading, is_active, created_date, lang_code)
SELECT 79, 'कर्मचारी उपस्थिति', 14, '/dashboard/attendance/employee-attendance', 'bi-people', 5, FALSE, TRUE, CURRENT_TIMESTAMP, 2
WHERE NOT EXISTS (SELECT 1 FROM menu.menu_master WHERE menu_id = 79 AND lang_code = 2);

INSERT INTO menu.menu_master (menu_id, menu_name, parent_id, route_url, icon_class, display_order, is_heading, is_active, created_date, lang_code)
SELECT 80, 'Approval History', 14, '/dashboard/attendance/approval-history', 'bi-journal-check', 6, FALSE, TRUE, CURRENT_TIMESTAMP, 1
WHERE NOT EXISTS (SELECT 1 FROM menu.menu_master WHERE menu_id = 80 AND lang_code = 1);

INSERT INTO menu.menu_master (menu_id, menu_name, parent_id, route_url, icon_class, display_order, is_heading, is_active, created_date, lang_code)
SELECT 80, 'अनुमोदन इतिहास', 14, '/dashboard/attendance/approval-history', 'bi-journal-check', 6, FALSE, TRUE, CURRENT_TIMESTAMP, 2
WHERE NOT EXISTS (SELECT 1 FROM menu.menu_master WHERE menu_id = 80 AND lang_code = 2);

INSERT INTO menu.menu_master (menu_id, menu_name, parent_id, route_url, icon_class, display_order, is_heading, is_active, created_date, lang_code)
SELECT 81, 'Attendance Policy', 14, '/dashboard/attendance/policy', 'bi-sliders', 7, FALSE, TRUE, CURRENT_TIMESTAMP, 1
WHERE NOT EXISTS (SELECT 1 FROM menu.menu_master WHERE menu_id = 81 AND lang_code = 1);

INSERT INTO menu.menu_master (menu_id, menu_name, parent_id, route_url, icon_class, display_order, is_heading, is_active, created_date, lang_code)
SELECT 81, 'उपस्थिति नीति', 14, '/dashboard/attendance/policy', 'bi-sliders', 7, FALSE, TRUE, CURRENT_TIMESTAMP, 2
WHERE NOT EXISTS (SELECT 1 FROM menu.menu_master WHERE menu_id = 81 AND lang_code = 2);

-- Role-Menu Mappings
-- Ensure parent Attendance (14) for EMP, RPO, DADM, SUP
INSERT INTO menu.role_menu_mapping (user_role_id, menu_id, is_active, created_date)
SELECT r, 14, TRUE, CURRENT_TIMESTAMP
FROM (VALUES ('EMP'), ('RPO'), ('DADM'), ('SUP')) AS roles(r)
WHERE NOT EXISTS (
    SELECT 1 FROM menu.role_menu_mapping rm WHERE rm.user_role_id = roles.r AND rm.menu_id = 14
);

-- Officer submenus (78, 79, 80) for RPO, DADM, SUP
INSERT INTO menu.role_menu_mapping (user_role_id, menu_id, is_active, created_date)
SELECT r, m, TRUE, CURRENT_TIMESTAMP
FROM (VALUES ('RPO'), ('DADM'), ('SUP')) AS roles(r)
CROSS JOIN (VALUES (78), (79), (80)) AS menus(m)
WHERE NOT EXISTS (
    SELECT 1 FROM menu.role_menu_mapping rm WHERE rm.user_role_id = roles.r AND rm.menu_id = menus.m
);

-- Admin policy submenu (81) for DADM, SUP
INSERT INTO menu.role_menu_mapping (user_role_id, menu_id, is_active, created_date)
SELECT r, 81, TRUE, CURRENT_TIMESTAMP
FROM (VALUES ('DADM'), ('SUP')) AS roles(r)
WHERE NOT EXISTS (
    SELECT 1 FROM menu.role_menu_mapping rm WHERE rm.user_role_id = roles.r AND rm.menu_id = 81
);

-- Reports (46) for SUP as well
INSERT INTO menu.role_menu_mapping (user_role_id, menu_id, is_active, created_date)
SELECT 'SUP', 46, TRUE, CURRENT_TIMESTAMP
WHERE NOT EXISTS (
    SELECT 1 FROM menu.role_menu_mapping rm WHERE rm.user_role_id = 'SUP' AND rm.menu_id = 46
);

COMMIT;
