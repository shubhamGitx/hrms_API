-- ============================================================================
-- Payroll Schema Sync Script: hrms_dev -> hrms_development (payroll only)
-- Generated: 2026-12-01
-- Scope: payroll tables, columns, constraints, indexes, sequences, and functions.
-- Safe to run against hrms_development: preserves existing m_pay_matrix,
-- m_pay_components, and t_employee_salary_headers data; aborts if legacy
-- transactional tables contain rows.
-- ============================================================================

BEGIN;

CREATE SCHEMA IF NOT EXISTS payroll;

-- ----------------------------------------------------------------------------
-- 1. Alter existing master tables (preserve existing rows)
-- ----------------------------------------------------------------------------
ALTER TABLE payroll.m_pay_matrix
    ADD COLUMN IF NOT EXISTS order_no character varying(60) NOT NULL DEFAULT 'FIN/2026/01',
    ADD COLUMN IF NOT EXISTS is_active boolean NOT NULL DEFAULT true;

DO $$
BEGIN
    IF EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_schema = 'payroll' AND table_name = 'm_pay_components' AND column_name = 'is_prorated'
    ) AND NOT EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_schema = 'payroll' AND table_name = 'm_pay_components' AND column_name = 'is_lop'
    ) THEN
        ALTER TABLE payroll.m_pay_components RENAME COLUMN is_prorated TO is_lop;
    END IF;
END $$;

-- ----------------------------------------------------------------------------
-- 2. Create missing master/config tables in payroll
-- ----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS payroll.m_office_payroll_config (
    office_id bigint NOT NULL,
    ddo_code character varying(30) NOT NULL,
    attendance_cycle_type character varying(20) NOT NULL DEFAULT 'CUTOFF_CYCLE'::character varying,
    attendance_cutoff_day integer NOT NULL DEFAULT 20,
    payroll_run_day integer NOT NULL DEFAULT 25,
    is_active boolean NOT NULL DEFAULT true,
    CONSTRAINT m_office_payroll_config_pkey PRIMARY KEY (office_id),
    CONSTRAINT m_office_payroll_config_attendance_cutoff_day_check CHECK ((attendance_cutoff_day >= 15) AND (attendance_cutoff_day <= 28)),
    CONSTRAINT m_office_payroll_config_attendance_cycle_type_check CHECK ((attendance_cycle_type)::text = ANY (ARRAY['CUTOFF_CYCLE'::text, 'CALENDAR_CARRY_FWD'::text])),
    CONSTRAINT m_office_payroll_config_payroll_run_day_check CHECK ((payroll_run_day >= 1) AND (payroll_run_day <= 28))
);

CREATE TABLE IF NOT EXISTS payroll.m_pay_levels (
    pay_level_id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    level_code character varying(20) NOT NULL,
    level_name character varying(100) NOT NULL,
    display_order integer NOT NULL DEFAULT 1,
    is_active boolean NOT NULL DEFAULT true,
    created_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT m_pay_levels_level_code_key UNIQUE (level_code)
);

-- Seed pay levels (preserving any level codes already present in m_pay_matrix)
INSERT INTO payroll.m_pay_levels (level_code, level_name, display_order, is_active)
VALUES
    ('L1', 'Pay Level L1', 1, true),
    ('L2', 'Pay Level L2', 2, true),
    ('L3', 'Pay Level L3', 3, true),
    ('L4', 'Pay Level L4', 4, true),
    ('L5', 'Pay Level L5', 5, true)
ON CONFLICT (level_code) DO NOTHING;

INSERT INTO payroll.m_pay_levels (level_code, level_name, display_order, is_active)
SELECT DISTINCT
    pm.level_code,
    'Pay Level ' || pm.level_code,
    99,
    true
FROM payroll.m_pay_matrix pm
WHERE pm.level_code IS NOT NULL
ON CONFLICT (level_code) DO NOTHING;

-- ----------------------------------------------------------------------------
-- 3. Replace legacy empty transactional tables if still on old schema
-- ----------------------------------------------------------------------------
DO $$
DECLARE
    v_cnt bigint;
BEGIN
    IF EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_schema = 'payroll' AND table_name = 't_payroll_batches' AND column_name = 'net_payable'
    ) THEN
        SELECT COUNT(*) INTO v_cnt FROM payroll.t_payroll_batches;
        IF v_cnt > 0 THEN
            RAISE EXCEPTION 'payroll.t_payroll_batches has % rows with legacy columns; migrate data before replacing.', v_cnt;
        END IF;
        SELECT COUNT(*) INTO v_cnt FROM payroll.t_payroll_employee_slips;
        IF v_cnt > 0 THEN
            RAISE EXCEPTION 'payroll.t_payroll_employee_slips has % rows with legacy columns; migrate data before replacing.', v_cnt;
        END IF;
        SELECT COUNT(*) INTO v_cnt FROM payroll.t_payroll_approval_logs;
        IF v_cnt > 0 THEN
            RAISE EXCEPTION 'payroll.t_payroll_approval_logs has % rows with legacy columns; migrate data before replacing.', v_cnt;
        END IF;

        DROP TABLE IF EXISTS payroll.t_payroll_approval_logs CASCADE;
        DROP TABLE IF EXISTS payroll.t_payroll_employee_slips CASCADE;
        DROP TABLE IF EXISTS payroll.t_payroll_batches CASCADE;
    END IF;

    IF EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_schema = 'payroll' AND table_name = 't_monthly_attendance' AND column_name = 'attendance_status'
    ) THEN
        SELECT COUNT(*) INTO v_cnt FROM payroll.t_monthly_attendance;
        IF v_cnt > 0 THEN
            RAISE EXCEPTION 'payroll.t_monthly_attendance has % rows with legacy columns; migrate data before replacing.', v_cnt;
        END IF;

        DROP TABLE IF EXISTS payroll.t_monthly_attendance CASCADE;
    END IF;
END $$;

-- ----------------------------------------------------------------------------
-- 4. Create new/updated transactional tables in payroll
-- ----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS payroll.t_employee_salary_holds (
    hold_id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    office_id bigint NOT NULL,
    employee_id bigint NOT NULL REFERENCES employee.employee_master(employee_id),
    hold_type character varying(20) NOT NULL DEFAULT 'STOP_PROCESS'::character varying,
    reason_category character varying(40) NOT NULL DEFAULT 'ADMIN_DIRECTION'::character varying,
    effective_from_ym integer NOT NULL,
    effective_to_ym integer,
    order_no character varying(60) NOT NULL,
    order_date date NOT NULL DEFAULT CURRENT_DATE,
    remarks text,
    status character varying(15) NOT NULL DEFAULT 'ACTIVE'::character varying,
    created_by character varying(50) NOT NULL,
    created_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    released_by character varying(50),
    released_at timestamp with time zone,
    release_order_no character varying(60),
    release_remarks text,
    CONSTRAINT t_employee_salary_holds_hold_type_check CHECK ((hold_type)::text = ANY (ARRAY['STOP_PROCESS'::text, 'PAYMENT_HOLD'::text])),
    CONSTRAINT t_employee_salary_holds_reason_category_check CHECK ((reason_category)::text = ANY (ARRAY['DISCIPLINARY'::text, 'UNAUTHORIZED_ABSENCE'::text, 'JOINING_PENDING'::text, 'VIGILANCE_CLEARANCE'::text, 'DOCUMENT_PENDING'::text, 'ADMIN_DIRECTION'::text])),
    CONSTRAINT t_employee_salary_holds_status_check CHECK ((status)::text = ANY (ARRAY['ACTIVE'::text, 'RELEASED'::text]))
);

CREATE INDEX IF NOT EXISTS ix_salary_holds_office_status
    ON payroll.t_employee_salary_holds USING btree (office_id, status, effective_from_ym);

CREATE TABLE IF NOT EXISTS payroll.t_monthly_attendance (
    attendance_id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    office_id bigint NOT NULL,
    employee_id bigint NOT NULL REFERENCES employee.employee_master(employee_id),
    pay_year integer NOT NULL,
    pay_month integer NOT NULL,
    attendance_from date NOT NULL,
    attendance_to date NOT NULL,
    total_days integer NOT NULL,
    lop_days numeric(4,1) NOT NULL DEFAULT 0.0,
    prev_month_lop_days numeric(4,1) NOT NULL DEFAULT 0.0,
    paid_days numeric(4,1) GENERATED ALWAYS AS (GREATEST(((total_days)::numeric - (lop_days + prev_month_lop_days)), (0)::numeric)) STORED,
    status character varying(15) NOT NULL DEFAULT 'DRAFT'::character varying,
    locked_by character varying(50),
    locked_at timestamp with time zone,
    CONSTRAINT t_monthly_attendance_employee_id_pay_year_pay_month_key UNIQUE (employee_id, pay_year, pay_month),
    CONSTRAINT t_monthly_attendance_lop_days_check CHECK (lop_days >= (0)::numeric),
    CONSTRAINT t_monthly_attendance_pay_month_check CHECK ((pay_month >= 1) AND (pay_month <= 12)),
    CONSTRAINT t_monthly_attendance_prev_month_lop_days_check CHECK (prev_month_lop_days >= (0)::numeric),
    CONSTRAINT t_monthly_attendance_status_check CHECK ((status)::text = ANY (ARRAY['DRAFT'::text, 'LOCKED'::text])),
    CONSTRAINT t_monthly_attendance_total_days_check CHECK (total_days > 0)
);

CREATE TABLE IF NOT EXISTS payroll.t_payroll_batches (
    batch_id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    office_id bigint NOT NULL,
    pay_year integer NOT NULL,
    pay_month integer NOT NULL,
    financial_year character varying(10) NOT NULL,
    bill_type character varying(20) NOT NULL,
    bill_seq integer NOT NULL DEFAULT 1,
    bill_no character varying(60),
    staff_count integer NOT NULL DEFAULT 0,
    total_gross numeric(14,2) NOT NULL DEFAULT 0.00,
    total_deductions numeric(14,2) NOT NULL DEFAULT 0.00,
    total_net_payable numeric(14,2) NOT NULL DEFAULT 0.00,
    status character varying(20) NOT NULL DEFAULT 'DRAFT'::character varying,
    return_remarks text,
    created_by character varying(50) NOT NULL,
    created_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    submitted_at timestamp with time zone,
    CONSTRAINT t_payroll_batches_office_id_pay_year_pay_month_bill_type_bi_key UNIQUE (office_id, pay_year, pay_month, bill_type, bill_seq),
    CONSTRAINT t_payroll_batches_bill_type_check CHECK ((bill_type)::text = ANY (ARRAY['REGULAR'::text, 'SUPPLEMENTARY'::text, 'ARREAR'::text])),
    CONSTRAINT t_payroll_batches_pay_month_check CHECK ((pay_month >= 1) AND (pay_month <= 12)),
    CONSTRAINT t_payroll_batches_status_check CHECK ((status)::text = ANY (ARRAY['DRAFT'::text, 'SUBMITTED'::text, 'VERIFIED'::text, 'RETURNED'::text, 'DDO_APPROVED'::text, 'DISBURSED'::text]))
);

CREATE TABLE IF NOT EXISTS payroll.t_monthly_adjustments (
    adjustment_id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    office_id bigint NOT NULL,
    employee_id bigint NOT NULL REFERENCES employee.employee_master(employee_id),
    pay_year integer NOT NULL,
    pay_month integer NOT NULL,
    component_id bigint NOT NULL REFERENCES payroll.m_pay_components(component_id),
    amount numeric(12,2) NOT NULL,
    order_no character varying(60) NOT NULL,
    remarks character varying(250),
    batch_id bigint REFERENCES payroll.t_payroll_batches(batch_id) ON DELETE SET NULL,
    created_by character varying(50) NOT NULL,
    created_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT t_monthly_adjustments_amount_check CHECK (amount > (0)::numeric),
    CONSTRAINT t_monthly_adjustments_pay_month_check CHECK ((pay_month >= 1) AND (pay_month <= 12))
);

CREATE TABLE IF NOT EXISTS payroll.t_payroll_approval_logs (
    log_id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    batch_id bigint NOT NULL REFERENCES payroll.t_payroll_batches(batch_id) ON DELETE CASCADE,
    action_by character varying(50) NOT NULL,
    role_name character varying(20) NOT NULL,
    action_type character varying(20) NOT NULL,
    remarks text,
    action_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE IF NOT EXISTS payroll.t_payroll_employee_slips (
    slip_id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    batch_id bigint NOT NULL REFERENCES payroll.t_payroll_batches(batch_id) ON DELETE CASCADE,
    employee_id bigint NOT NULL REFERENCES employee.employee_master(employee_id),
    office_id bigint NOT NULL,
    designation_id bigint,
    salary_header_id bigint REFERENCES payroll.t_employee_salary_headers(salary_header_id),
    bank_account_no character varying(40),
    ifsc_code character varying(20),
    total_days integer NOT NULL,
    lop_days numeric(4,1) NOT NULL DEFAULT 0.0,
    paid_days numeric(4,1) NOT NULL DEFAULT 0.0,
    gross_earnings numeric(14,2) NOT NULL DEFAULT 0.00,
    total_deductions numeric(14,2) NOT NULL DEFAULT 0.00,
    net_payable numeric(14,2) NOT NULL DEFAULT 0.00,
    is_on_hold boolean NOT NULL DEFAULT false,
    hold_reason character varying(150),
    payment_status character varying(20) NOT NULL DEFAULT 'PENDING'::character varying,
    utr_no character varying(40),
    payment_date date,
    CONSTRAINT t_payroll_employee_slips_batch_id_employee_id_key UNIQUE (batch_id, employee_id),
    CONSTRAINT t_payroll_employee_slips_payment_status_check CHECK ((payment_status)::text = ANY (ARRAY['PENDING'::text, 'PAID'::text, 'FAILED'::text]))
);

CREATE TABLE IF NOT EXISTS payroll.t_payroll_slip_components (
    slip_component_id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    slip_id bigint NOT NULL REFERENCES payroll.t_payroll_employee_slips(slip_id) ON DELETE CASCADE,
    component_id bigint NOT NULL REFERENCES payroll.m_pay_components(component_id),
    component_code character varying(30) NOT NULL,
    component_name character varying(100) NOT NULL,
    component_type character varying(20) NOT NULL,
    calc_priority integer NOT NULL,
    configured_amount numeric(14,2) NOT NULL DEFAULT 0.00,
    calculated_amount numeric(14,2) NOT NULL DEFAULT 0.00,
    proration_note character varying(150)
);

-- ----------------------------------------------------------------------------
-- 5. Drop conflicting / signature-changed legacy payroll functions
-- ----------------------------------------------------------------------------
DROP FUNCTION IF EXISTS payroll.fn_get_salary_configuration_summary();
DROP FUNCTION IF EXISTS payroll.fn_count_salary_configuration_employees(text, bigint, bigint);
DROP FUNCTION IF EXISTS payroll.fn_get_salary_configuration_employees(text, bigint, bigint, integer, integer);
DROP FUNCTION IF EXISTS payroll.fn_get_salary_pay_matrix_lookup();
DROP FUNCTION IF EXISTS payroll.fn_get_pay_matrix();
DROP FUNCTION IF EXISTS payroll.fn_get_pay_matrix_by_id(bigint);
DROP FUNCTION IF EXISTS payroll.fn_revise_pay_matrix(bigint, numeric, date);
DROP FUNCTION IF EXISTS payroll.fn_update_pay_matrix(bigint, text, integer, numeric, date, date);

-- ----------------------------------------------------------------------------
-- 6. Recreate / add all payroll functions from hrms_dev
-- ----------------------------------------------------------------------------
CREATE OR REPLACE FUNCTION payroll.check_salary_version_basic()
 RETURNS trigger
 LANGUAGE plpgsql
AS $function$

DECLARE

    basic_id bigint;

    employee_rate numeric;

    basic_count bigint;

    basic_amount numeric;

BEGIN

    IF NOT EXISTS (SELECT 1 FROM payroll.m_salary_status

                   WHERE salary_status_id = NEW.salary_status_id AND upper(code) IN ('DRAFT','LOCKED')) THEN

        RETURN NULL;

    END IF;

    SELECT component_id INTO basic_id FROM payroll.m_pay_components

    WHERE upper(btrim(code)) = 'BASIC' AND is_active AND is_matrix_linked

    FOR SHARE;

    IF basic_id IS NULL THEN

        RAISE EXCEPTION 'Configure and activate BASIC as a matrix-linked fixed earning before saving this salary.'

            USING ERRCODE = 'P4501';

    END IF;



    SELECT pm.sanctioned_amount INTO employee_rate

    FROM employee.employee_master em

    JOIN payroll.m_pay_matrix pm ON pm.pay_matrix_id = em.pay_matrix_id

    WHERE em.employee_id = NEW.employee_id AND pm.pay_matrix_id = NEW.pay_matrix_id

      AND NEW.effective_from >= pm.effective_from

      AND (pm.effective_to IS NULL OR NEW.effective_from <= pm.effective_to)

    FOR SHARE OF em, pm;

    IF employee_rate IS NULL OR employee_rate <= 0 THEN

        RAISE EXCEPTION 'A valid assigned pay matrix rate is required for this employee and salary effective date.'

            USING ERRCODE = 'P4501';

    END IF;

    SELECT count(*), min(monthly_amount) INTO basic_count, basic_amount

    FROM payroll.t_employee_salary_components

    WHERE salary_header_id = NEW.salary_header_id AND component_id = basic_id;

    IF basic_count <> 1 OR basic_amount IS DISTINCT FROM employee_rate THEN

        RAISE EXCEPTION 'Salary must contain exactly one BASIC line at the employee matrix rate of %.', employee_rate

            USING ERRCODE = 'P4501';

    END IF;

    RETURN NULL;

END;

$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_change_pay_component_status(p_component_id bigint, p_is_active boolean)
 RETURNS integer
 LANGUAGE plpgsql
AS $function$
DECLARE
    v_rows INTEGER;
BEGIN
    UPDATE payroll.m_pay_components
    SET is_active = p_is_active
    WHERE component_id = p_component_id;

    GET DIAGNOSTICS v_rows = ROW_COUNT;

    RETURN v_rows;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_change_pay_matrix_status(p_pay_matrix_id bigint, p_is_active boolean)
 RETURNS integer
 LANGUAGE plpgsql
AS $function$
DECLARE
    v_rows integer;
BEGIN
    UPDATE payroll.m_pay_matrix
    SET is_active = p_is_active
    WHERE pay_matrix_id = p_pay_matrix_id;

    GET DIAGNOSTICS v_rows = ROW_COUNT;
    RETURN v_rows;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_count_pay_components(p_search text, p_component_type_id bigint, p_calc_type_id bigint, p_is_active boolean)
 RETURNS integer
 LANGUAGE plpgsql
AS $function$
DECLARE
    v_total INTEGER;
BEGIN
    SELECT COUNT(*)::INTEGER
    INTO v_total
    FROM payroll.m_pay_components pc
    WHERE
        (
            COALESCE(TRIM(p_search), '') = ''
            OR pc.code ILIKE '%' || TRIM(p_search) || '%'
            OR pc.name ILIKE '%' || TRIM(p_search) || '%'
        )
        AND (p_component_type_id IS NULL
             OR pc.component_type_id = p_component_type_id)
        AND (p_calc_type_id IS NULL
             OR pc.calc_type_id = p_calc_type_id)
        AND (p_is_active IS NULL
             OR pc.is_active = p_is_active);

    RETURN v_total;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_count_pay_matrix(p_search text, p_level_code text, p_is_active boolean, p_effective_scope text)
 RETURNS bigint
 LANGUAGE plpgsql
AS $function$
DECLARE
    v_total bigint;
BEGIN
    SELECT COUNT(*)::BIGINT
    INTO v_total
    FROM payroll.m_pay_matrix pm
    WHERE (COALESCE(TRIM(p_search), '') = ''
           OR pm.level_code ILIKE '%' || TRIM(p_search) || '%'
           OR pm.order_no ILIKE '%' || TRIM(p_search) || '%'
           OR CAST(pm.cell_no AS TEXT) ILIKE '%' || TRIM(p_search) || '%')
      AND (COALESCE(TRIM(p_level_code), '') = ''
           OR UPPER(pm.level_code) = UPPER(TRIM(p_level_code)))
      AND (p_is_active IS NULL OR pm.is_active = p_is_active)
      AND (
            COALESCE(UPPER(TRIM(p_effective_scope)), 'ALL') = 'ALL'
            OR (UPPER(TRIM(p_effective_scope)) = 'CURRENT'
                AND CURRENT_DATE >= pm.effective_from
                AND (pm.effective_to IS NULL OR CURRENT_DATE <= pm.effective_to))
            OR (UPPER(TRIM(p_effective_scope)) = 'CLOSED'
                AND pm.effective_to IS NOT NULL
                AND pm.effective_to < CURRENT_DATE)
            OR (UPPER(TRIM(p_effective_scope)) = 'UPCOMING'
                AND pm.effective_from > CURRENT_DATE)
          );

    RETURN v_total;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_count_salary_configuration_employees(p_search text, p_designation_id bigint, p_salary_status_id bigint, p_office_id bigint DEFAULT NULL::bigint)
 RETURNS integer
 LANGUAGE plpgsql
AS $function$
DECLARE
    v_count integer;
BEGIN
    SELECT COUNT(*)::INTEGER
    INTO v_count
    FROM employee.employee_master em
    LEFT JOIN LATERAL (
        SELECT h.salary_status_id
        FROM payroll.t_employee_salary_headers h
        WHERE h.employee_id = em.employee_id
        ORDER BY h.created_on DESC, h.salary_header_id DESC
        LIMIT 1
    ) sh ON TRUE
    WHERE (p_office_id IS NULL OR em.office_id = p_office_id)
      AND (
            COALESCE(TRIM(p_search), '') = ''
            OR em.emp_name ILIKE '%' || TRIM(p_search) || '%'
            OR em.contract_no ILIKE '%' || TRIM(p_search) || '%'
          )
      AND (p_designation_id IS NULL OR em.designation_id = p_designation_id)
      AND (p_salary_status_id IS NULL OR sh.salary_status_id = p_salary_status_id);

    RETURN v_count;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_get_calculation_types()
 RETURNS TABLE("CalcTypeId" bigint, "Code" character varying, "Name" character varying)
 LANGUAGE plpgsql
AS $function$
BEGIN
    RETURN QUERY
    SELECT
        ct.calc_type_id,
        ct.code::VARCHAR,
        ct.name::VARCHAR
    FROM payroll.m_calculation_types ct
    WHERE ct.is_active = TRUE
    ORDER BY ct.name;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_get_component_types()
 RETURNS TABLE("ComponentTypeId" bigint, "Code" character varying, "Name" character varying)
 LANGUAGE plpgsql
AS $function$
BEGIN
    RETURN QUERY
    SELECT
        ct.component_type_id,
        ct.code::VARCHAR,
        ct.name::VARCHAR
    FROM payroll.m_component_types ct
    WHERE ct.is_active = TRUE
    ORDER BY ct.name;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_get_next_pay_matrix_cell(p_level_code text)
 RETURNS integer
 LANGUAGE plpgsql
AS $function$
DECLARE
    v_level_code text := UPPER(TRIM(COALESCE(p_level_code, '')));
    v_next_cell integer;
BEGIN
    IF v_level_code = '' THEN
        RAISE EXCEPTION 'Pay level code is required.' USING ERRCODE = '22023';
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM payroll.m_pay_levels
        WHERE UPPER(TRIM(level_code)) = v_level_code AND is_active = TRUE
    ) THEN
        RAISE EXCEPTION 'Invalid or inactive pay level code.' USING ERRCODE = '23503';
    END IF;

    SELECT (COALESCE(MAX(pm.cell_no), 0) + 1)::INTEGER
    INTO v_next_cell
    FROM payroll.m_pay_matrix pm
    WHERE UPPER(TRIM(pm.level_code)) = v_level_code;

    RETURN v_next_cell;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_get_pay_component_by_id(p_component_id bigint)
 RETURNS TABLE("ComponentId" bigint, "Code" character varying, "Name" character varying, "ComponentTypeId" bigint, "ComponentTypeName" character varying, "CalcTypeId" bigint, "CalcTypeName" character varying, "CalcPriority" integer, "IsProrated" boolean, "IsTaxable" boolean, "IsActive" boolean, "DefaultValue" numeric, "DefaultBaseComponentCode" character varying, "DefaultMaxCap" numeric, "DefaultFormula" text, "IsMatrixLinked" boolean)
 LANGUAGE plpgsql
AS $function$
BEGIN
    RETURN QUERY
    SELECT
        pc.component_id,
        pc.code::varchar,
        pc.name::varchar,
        pc.component_type_id,
        ct.name::varchar,
        pc.calc_type_id,
        calc.name::varchar,
        pc.calc_priority,
        pc.is_lop AS "IsProrated",
        pc.is_taxable,
        pc.is_active,
        pc.default_value,
        pc.default_base_component_code::varchar,
        pc.default_max_cap,
        pc.default_formula,
        pc.is_matrix_linked
    FROM payroll.m_pay_components pc
    INNER JOIN payroll.m_component_types ct
        ON ct.component_type_id = pc.component_type_id
    INNER JOIN payroll.m_calculation_types calc
        ON calc.calc_type_id = pc.calc_type_id
    WHERE pc.component_id = p_component_id;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_get_pay_component_summary()
 RETURNS TABLE("TotalComponents" bigint, "ActiveComponents" bigint, "InactiveComponents" bigint, "Earnings" bigint, "Deductions" bigint, "EmployerContributions" bigint)
 LANGUAGE plpgsql
AS $function$
BEGIN
    RETURN QUERY
    SELECT
        COUNT(*)::BIGINT,
        COUNT(*) FILTER (WHERE pc.is_active = TRUE)::BIGINT,
        COUNT(*) FILTER (WHERE pc.is_active = FALSE)::BIGINT,

        COUNT(*) FILTER (
            WHERE UPPER(ct.code) = 'EARNING'
        )::BIGINT,

        COUNT(*) FILTER (
            WHERE UPPER(ct.code) = 'DEDUCTION'
        )::BIGINT,

        COUNT(*) FILTER (
            WHERE UPPER(ct.code) = 'EMPLOYER_CONTRIB'
        )::BIGINT

    FROM payroll.m_pay_components pc
    INNER JOIN payroll.m_component_types ct
        ON ct.component_type_id = pc.component_type_id;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_get_pay_components(p_search text, p_component_type_id bigint, p_calc_type_id bigint, p_is_active boolean, p_page_size integer, p_offset integer)
 RETURNS TABLE("ComponentId" bigint, "Code" character varying, "Name" character varying, "ComponentTypeId" bigint, "ComponentTypeName" character varying, "CalcTypeId" bigint, "CalcTypeName" character varying, "CalcPriority" integer, "IsProrated" boolean, "IsTaxable" boolean, "IsActive" boolean, "DefaultValue" numeric, "DefaultBaseComponentCode" character varying, "DefaultMaxCap" numeric, "DefaultFormula" text, "IsMatrixLinked" boolean)
 LANGUAGE plpgsql
AS $function$
BEGIN
    RETURN QUERY
    SELECT
        pc.component_id,
        pc.code::varchar,
        pc.name::varchar,
        pc.component_type_id,
        ct.name::varchar,
        pc.calc_type_id,
        calc.name::varchar,
        pc.calc_priority,
        pc.is_lop AS "IsProrated",
        pc.is_taxable,
        pc.is_active,
        pc.default_value,
        pc.default_base_component_code::varchar,
        pc.default_max_cap,
        pc.default_formula,
        pc.is_matrix_linked
    FROM payroll.m_pay_components pc
    INNER JOIN payroll.m_component_types ct
        ON ct.component_type_id = pc.component_type_id
    INNER JOIN payroll.m_calculation_types calc
        ON calc.calc_type_id = pc.calc_type_id
    WHERE (COALESCE(TRIM(p_search), '') = ''
           OR pc.code ILIKE '%' || TRIM(p_search) || '%'
           OR pc.name ILIKE '%' || TRIM(p_search) || '%')
      AND (p_component_type_id IS NULL OR pc.component_type_id = p_component_type_id)
      AND (p_calc_type_id IS NULL OR pc.calc_type_id = p_calc_type_id)
      AND (p_is_active IS NULL OR pc.is_active = p_is_active)
    ORDER BY pc.component_id DESC
    LIMIT GREATEST(COALESCE(p_page_size, 10), 1)
    OFFSET GREATEST(COALESCE(p_offset, 0), 0);
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_get_pay_level_lookup()
 RETURNS TABLE("PayLevelId" bigint, "LevelCode" character varying, "LevelName" character varying, "DisplayOrder" integer, "NextCellNo" integer)
 LANGUAGE plpgsql
AS $function$
BEGIN
    RETURN QUERY
    SELECT
        pl.pay_level_id,
        pl.level_code::VARCHAR,
        pl.level_name::VARCHAR,
        pl.display_order,
        (COALESCE(MAX(pm.cell_no), 0) + 1)::INTEGER AS next_cell_no
    FROM payroll.m_pay_levels pl
    LEFT JOIN payroll.m_pay_matrix pm
        ON UPPER(TRIM(pm.level_code)) = UPPER(TRIM(pl.level_code))
    WHERE pl.is_active = TRUE
    GROUP BY pl.pay_level_id, pl.level_code, pl.level_name, pl.display_order
    ORDER BY pl.display_order ASC, pl.level_code ASC;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_get_pay_matrix(p_search text, p_level_code text, p_is_active boolean, p_effective_scope text, p_page_size integer, p_offset integer)
 RETURNS TABLE("PayMatrixId" bigint, "LevelCode" character varying, "CellNo" integer, "SanctionedAmount" numeric, "EffectiveFrom" date, "EffectiveTo" date, "OrderNo" character varying, "IsActive" boolean, "IsCurrentlyEffective" boolean)
 LANGUAGE plpgsql
AS $function$
BEGIN
    RETURN QUERY
    SELECT
        pm.pay_matrix_id,
        pm.level_code::VARCHAR,
        pm.cell_no,
        pm.sanctioned_amount,
        pm.effective_from,
        pm.effective_to,
        pm.order_no::VARCHAR,
        pm.is_active,
        (pm.is_active = TRUE
         AND CURRENT_DATE >= pm.effective_from
         AND (pm.effective_to IS NULL OR CURRENT_DATE <= pm.effective_to)) AS is_currently_effective
    FROM payroll.m_pay_matrix pm
    WHERE (COALESCE(TRIM(p_search), '') = ''
           OR pm.level_code ILIKE '%' || TRIM(p_search) || '%'
           OR pm.order_no ILIKE '%' || TRIM(p_search) || '%'
           OR CAST(pm.cell_no AS TEXT) ILIKE '%' || TRIM(p_search) || '%')
      AND (COALESCE(TRIM(p_level_code), '') = ''
           OR UPPER(pm.level_code) = UPPER(TRIM(p_level_code)))
      AND (p_is_active IS NULL OR pm.is_active = p_is_active)
      AND (
            COALESCE(UPPER(TRIM(p_effective_scope)), 'ALL') = 'ALL'
            OR (UPPER(TRIM(p_effective_scope)) = 'CURRENT'
                AND CURRENT_DATE >= pm.effective_from
                AND (pm.effective_to IS NULL OR CURRENT_DATE <= pm.effective_to))
            OR (UPPER(TRIM(p_effective_scope)) = 'CLOSED'
                AND pm.effective_to IS NOT NULL
                AND pm.effective_to < CURRENT_DATE)
            OR (UPPER(TRIM(p_effective_scope)) = 'UPCOMING'
                AND pm.effective_from > CURRENT_DATE)
          )
    ORDER BY
        pm.level_code ASC,
        pm.cell_no ASC,
        pm.effective_from DESC
    LIMIT GREATEST(COALESCE(p_page_size, 10), 1)
    OFFSET GREATEST(COALESCE(p_offset, 0), 0);
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_get_pay_matrix_by_id(p_pay_matrix_id bigint)
 RETURNS TABLE("PayMatrixId" bigint, "LevelCode" character varying, "CellNo" integer, "SanctionedAmount" numeric, "EffectiveFrom" date, "EffectiveTo" date, "OrderNo" character varying, "IsActive" boolean, "IsCurrentlyEffective" boolean)
 LANGUAGE plpgsql
AS $function$
BEGIN
    RETURN QUERY
    SELECT
        pm.pay_matrix_id,
        pm.level_code::VARCHAR,
        pm.cell_no,
        pm.sanctioned_amount,
        pm.effective_from,
        pm.effective_to,
        pm.order_no::VARCHAR,
        pm.is_active,
        (pm.is_active = TRUE
         AND CURRENT_DATE >= pm.effective_from
         AND (pm.effective_to IS NULL OR CURRENT_DATE <= pm.effective_to)) AS is_currently_effective
    FROM payroll.m_pay_matrix pm
    WHERE pm.pay_matrix_id = p_pay_matrix_id;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_get_pay_matrix_summary()
 RETURNS TABLE("TotalCells" bigint, "ActiveCells" bigint, "InactiveCells" bigint, "CurrentlyEffective" bigint, "DistinctLevels" bigint)
 LANGUAGE plpgsql
AS $function$
BEGIN
    RETURN QUERY
    SELECT
        COUNT(*)::BIGINT,
        COUNT(*) FILTER (WHERE pm.is_active = TRUE)::BIGINT,
        COUNT(*) FILTER (WHERE pm.is_active = FALSE)::BIGINT,
        COUNT(*) FILTER (
            WHERE pm.is_active = TRUE
              AND CURRENT_DATE >= pm.effective_from
              AND (pm.effective_to IS NULL OR CURRENT_DATE <= pm.effective_to)
        )::BIGINT,
        COUNT(DISTINCT pm.level_code) FILTER (WHERE pm.is_active = TRUE)::BIGINT
    FROM payroll.m_pay_matrix pm;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_get_salary_configuration_by_id(p_employee_id bigint)
 RETURNS TABLE("EmployeeId" bigint, "SalaryConfigurationId" bigint, "EmployeeCode" character varying, "EmployeeName" character varying, "OfficeId" bigint, "OfficeName" character varying, "DesignationId" bigint, "DesignationName" character varying, "PayMatrixId" bigint, "PayLevel" character varying, "PayCell" character varying, "BasicPay" numeric, "ContractStartDate" date, "ContractEndDate" date, "SalaryStatusId" bigint, "SalaryStatus" character varying, "VersionNo" integer, "EffectiveFrom" date, "EffectiveTo" date, "NextIncrementDate" date, "ComponentsJson" text)
 LANGUAGE plpgsql
AS $function$
BEGIN
    RETURN QUERY
    SELECT
        em.employee_id::bigint,
        sh.salary_header_id::bigint,
        em.contract_no::varchar,
        em.emp_name::varchar,
        om.office_id::bigint,
        om.office_name::varchar,
        dm.designation_id::bigint,
        dm.designation_name::varchar,
        pm.pay_matrix_id::bigint,
        pm.level_code::varchar,
        pm.cell_no::varchar,
        pm.sanctioned_amount::numeric,
        ecd.contract_start_date::date,
        ecd.contract_end_date::date,
        ss.salary_status_id::bigint,
        ss.name::varchar,
        sh.version_no::integer,
        sh.effective_from::date,
        sh.effective_to::date,
        sh.next_increment_date::date,
        COALESCE(components.items, '[]'::jsonb)::text
    FROM employee.employee_master em
    LEFT JOIN LATERAL (
        SELECT h.*
        FROM payroll.t_employee_salary_headers h
        WHERE h.employee_id = em.employee_id
        ORDER BY h.created_on DESC, h.salary_header_id DESC
        LIMIT 1
    ) sh ON TRUE
    LEFT JOIN LATERAL (
        SELECT cd.contract_start_date, cd.contract_end_date
        FROM employee.employee_contract_details cd
        WHERE cd.employee_id = em.employee_id
          AND (sh.contract_id IS NULL OR cd.contract_id = sh.contract_id)
        ORDER BY cd.contract_start_date DESC, cd.contract_id DESC
        LIMIT 1
    ) ecd ON TRUE
    LEFT JOIN master.office_master om
        ON om.office_id = em.office_id AND om.lang_code = 1
    LEFT JOIN master.designation_master dm
        ON dm.designation_id = em.designation_id AND dm.lang_code = 1
    LEFT JOIN payroll.m_salary_status ss
        ON ss.salary_status_id = sh.salary_status_id
    LEFT JOIN payroll.m_pay_matrix pm
        ON pm.pay_matrix_id = COALESCE(sh.pay_matrix_id, em.pay_matrix_id)
    LEFT JOIN LATERAL (
        SELECT jsonb_agg(
            jsonb_build_object(
                'componentId', sc.component_id,
                'priority', sc.priority,
                'ruleInput', sc.rule_input,
                'monthlyAmount', sc.monthly_amount,
                'componentCode', pc.code,
                'componentName', pc.name,
                'componentTypeCode', ct.code
            )
            ORDER BY sc.priority, sc.component_id
        ) AS items
        FROM payroll.t_employee_salary_components sc
        LEFT JOIN payroll.m_pay_components pc
            ON pc.component_id = sc.component_id
        LEFT JOIN payroll.m_component_types ct
            ON ct.component_type_id = pc.component_type_id
        WHERE sc.salary_header_id = sh.salary_header_id
    ) components ON TRUE
    WHERE em.employee_id = p_employee_id;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_get_salary_configuration_employees(p_search text, p_designation_id bigint, p_salary_status_id bigint, p_page_size integer, p_offset integer, p_office_id bigint DEFAULT NULL::bigint)
 RETURNS TABLE("EmployeeId" bigint, "SalaryConfigurationId" bigint, "EmployeeCode" character varying, "EmployeeName" character varying, "OfficeId" bigint, "OfficeName" character varying, "DesignationId" bigint, "DesignationName" character varying, "PayMatrixId" bigint, "PayLevel" character varying, "PayCell" character varying, "BasicPay" numeric, "ContractStartDate" date, "ContractEndDate" date, "SalaryStatusId" bigint, "SalaryStatus" character varying)
 LANGUAGE plpgsql
AS $function$
BEGIN
    RETURN QUERY
    SELECT
        em.employee_id::BIGINT,
        sh.salary_header_id::BIGINT,
        em.contract_no::VARCHAR,
        em.emp_name::VARCHAR,
        om.office_id::BIGINT,
        om.office_name::VARCHAR,
        dm.designation_id::BIGINT,
        dm.designation_name::VARCHAR,
        pm.pay_matrix_id::BIGINT,
        pm.level_code::VARCHAR,
        pm.cell_no::VARCHAR,
        pm.sanctioned_amount::NUMERIC,
        ecd.contract_start_date::DATE,
        ecd.contract_end_date::DATE,
        ss.salary_status_id::BIGINT,
        ss.name::VARCHAR
    FROM employee.employee_master em
    LEFT JOIN LATERAL (
        SELECT h.*
        FROM payroll.t_employee_salary_headers h
        WHERE h.employee_id = em.employee_id
        ORDER BY h.created_on DESC, h.salary_header_id DESC
        LIMIT 1
    ) sh ON TRUE
    LEFT JOIN LATERAL (
        SELECT cd.*
        FROM employee.employee_contract_details cd
        WHERE cd.employee_id = em.employee_id
          AND (sh.contract_id IS NULL OR cd.contract_id = sh.contract_id)
        ORDER BY cd.contract_start_date DESC, cd.contract_id DESC
        LIMIT 1
    ) ecd ON TRUE
    LEFT JOIN master.office_master om
        ON om.office_id = em.office_id AND om.lang_code = 1
    LEFT JOIN master.designation_master dm
        ON dm.designation_id = em.designation_id AND dm.lang_code = 1
    LEFT JOIN payroll.m_pay_matrix pm
        ON pm.pay_matrix_id = COALESCE(sh.pay_matrix_id, em.pay_matrix_id)
    LEFT JOIN payroll.m_salary_status ss
        ON ss.salary_status_id = sh.salary_status_id
    WHERE (p_office_id IS NULL OR em.office_id = p_office_id)
      AND (
            COALESCE(TRIM(p_search), '') = ''
            OR em.emp_name ILIKE '%' || TRIM(p_search) || '%'
            OR em.contract_no ILIKE '%' || TRIM(p_search) || '%'
          )
      AND (p_designation_id IS NULL OR em.designation_id = p_designation_id)
      AND (p_salary_status_id IS NULL OR sh.salary_status_id = p_salary_status_id)
    ORDER BY em.employee_id DESC
    LIMIT GREATEST(COALESCE(p_page_size, 10), 1)
    OFFSET GREATEST(COALESCE(p_offset, 0), 0);
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_get_salary_configuration_summary(p_office_id bigint DEFAULT NULL::bigint)
 RETURNS TABLE("TotalEmployees" integer, "PendingDraft" integer, "Locked" integer)
 LANGUAGE plpgsql
AS $function$
BEGIN
    RETURN QUERY
    SELECT
        COUNT(*)::INTEGER AS "TotalEmployees",
        COUNT(*) FILTER (
            WHERE ss.code IS NULL OR UPPER(ss.code) IN ('PENDING', 'DRAFT')
        )::INTEGER AS "PendingDraft",
        COUNT(*) FILTER (
            WHERE UPPER(ss.code) = 'LOCKED'
        )::INTEGER AS "Locked"
    FROM employee.employee_master em
    LEFT JOIN LATERAL (
        SELECT sh.salary_status_id
        FROM payroll.t_employee_salary_headers sh
        WHERE sh.employee_id = em.employee_id
        ORDER BY sh.created_on DESC, sh.salary_header_id DESC
        LIMIT 1
    ) latest_sh ON TRUE
    LEFT JOIN payroll.m_salary_status ss
        ON ss.salary_status_id = latest_sh.salary_status_id
    WHERE p_office_id IS NULL OR em.office_id = p_office_id;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_get_salary_designation_lookup()
 RETURNS TABLE("DesignationId" bigint, "DesignationName" character varying)
 LANGUAGE plpgsql
AS $function$
BEGIN

    RETURN QUERY

    SELECT
        dm.designation_id,
        dm.designation_name::VARCHAR
    FROM master.designation_master dm
    WHERE dm.lang_code = 1
    ORDER BY dm.designation_name;

END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_get_salary_pay_matrix_lookup()
 RETURNS TABLE("PayMatrixId" bigint, "PayLevel" character varying, "PayCell" integer, "BasicPay" numeric, "EffectiveFrom" date, "EffectiveTo" date)
 LANGUAGE plpgsql
AS $function$
BEGIN
    RETURN QUERY
    SELECT
        pm.pay_matrix_id,
        pm.level_code::VARCHAR,
        pm.cell_no,
        pm.sanctioned_amount,
        pm.effective_from,
        pm.effective_to
    FROM payroll.m_pay_matrix pm
    WHERE pm.is_active = TRUE
      AND CURRENT_DATE >= pm.effective_from
      AND (
            pm.effective_to IS NULL
            OR CURRENT_DATE <= pm.effective_to
          )
    ORDER BY
        pm.level_code,
        pm.cell_no;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_get_salary_status_lookup()
 RETURNS TABLE("SalaryStatusId" bigint, "Code" character varying, "Name" character varying)
 LANGUAGE plpgsql
AS $function$
BEGIN
    RETURN QUERY
    SELECT
        ss.salary_status_id,
        ss.code::VARCHAR,
        ss.name::VARCHAR
    FROM payroll.m_salary_status ss
    WHERE ss.is_active = TRUE
    ORDER BY ss.salary_status_id;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_insert_pay_component(p_code text, p_name text, p_component_type_id bigint, p_calc_type_id bigint, p_calc_priority integer, p_default_value numeric, p_default_base_component_code text, p_default_max_cap numeric, p_default_formula text, p_is_matrix_linked boolean, p_is_prorated boolean, p_is_taxable boolean, p_is_active boolean)
 RETURNS bigint
 LANGUAGE plpgsql
AS $function$
DECLARE
    v_component_id bigint;
    v_component_type_code text;
    v_calc_type_code text;
BEGIN
    SELECT code INTO v_component_type_code
    FROM payroll.m_component_types
    WHERE component_type_id = p_component_type_id AND is_active = TRUE;
    IF NOT FOUND THEN
        RAISE EXCEPTION 'Invalid or inactive Component Type ID.' USING ERRCODE = '23503';
    END IF;

    SELECT code INTO v_calc_type_code
    FROM payroll.m_calculation_types
    WHERE calc_type_id = p_calc_type_id AND is_active = TRUE;
    IF NOT FOUND THEN
        RAISE EXCEPTION 'Invalid or inactive Calculation Type ID.' USING ERRCODE = '23503';
    END IF;

    IF (v_component_type_code = 'EARNING' AND p_calc_priority NOT BETWEEN 1 AND 9)
       OR (v_component_type_code = 'DEDUCTION' AND p_calc_priority NOT BETWEEN 10 AND 89)
       OR (v_component_type_code = 'EMPLOYER_CONTRIB' AND p_calc_priority < 90) THEN
        RAISE EXCEPTION 'Priority must be 1–9 for earnings, 10–89 for deductions, and 90 or higher for employer contributions.' USING ERRCODE = '22023';
    END IF;
    IF p_default_value < 0 OR p_default_max_cap < 0 THEN
        RAISE EXCEPTION 'Default value and maximum cap must be zero or greater.' USING ERRCODE = '22023';
    END IF;

    IF v_calc_type_code = 'FIXED' THEN
        IF p_is_matrix_linked AND p_default_value IS NOT NULL THEN
            RAISE EXCEPTION 'Matrix-linked fixed components must not have a default amount.' USING ERRCODE = '22023';
        ELSIF NOT p_is_matrix_linked AND p_default_value IS NULL THEN
            RAISE EXCEPTION 'A fixed component needs a default amount unless it is matrix-linked.' USING ERRCODE = '22023';
        END IF;
        IF p_default_base_component_code IS NOT NULL OR p_default_formula IS NOT NULL OR p_default_max_cap IS NOT NULL THEN
            RAISE EXCEPTION 'Fixed components do not accept a percentage base, formula, or maximum cap.' USING ERRCODE = '22023';
        END IF;
    ELSIF v_calc_type_code = 'PERCENTAGE' THEN
        IF p_is_matrix_linked OR p_default_value IS NULL OR NULLIF(TRIM(p_default_base_component_code), '') IS NULL THEN
            RAISE EXCEPTION 'Percentage components need a percentage and base component code, and cannot be matrix-linked.' USING ERRCODE = '22023';
        END IF;
        IF p_default_formula IS NOT NULL THEN
            RAISE EXCEPTION 'Percentage components do not accept a formula expression.' USING ERRCODE = '22023';
        END IF;
    ELSIF v_calc_type_code = 'FORMULA' THEN
        IF p_is_matrix_linked OR NULLIF(TRIM(p_default_formula), '') IS NULL THEN
            RAISE EXCEPTION 'Formula components need a formula expression and cannot be matrix-linked.' USING ERRCODE = '22023';
        END IF;
        IF p_default_value IS NOT NULL OR p_default_base_component_code IS NOT NULL THEN
            RAISE EXCEPTION 'Formula components do not accept a default value or percentage base component.' USING ERRCODE = '22023';
        END IF;
    END IF;

    INSERT INTO payroll.m_pay_components (
        code, name, component_type, calc_type, component_type_id, calc_type_id, calc_priority,
        default_value, default_base_component_code, default_max_cap, default_formula,
        is_matrix_linked, is_lop, is_taxable, is_active
    ) VALUES (
        UPPER(TRIM(p_code)), TRIM(p_name), v_component_type_code, v_calc_type_code,
        p_component_type_id, p_calc_type_id, p_calc_priority,
        CASE WHEN p_is_matrix_linked THEN NULL ELSE p_default_value END,
        NULLIF(UPPER(TRIM(p_default_base_component_code)), ''), p_default_max_cap,
        NULLIF(TRIM(p_default_formula), ''), p_is_matrix_linked,
        p_is_prorated, p_is_taxable, p_is_active
    ) RETURNING component_id INTO v_component_id;

    RETURN v_component_id;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_lock_salary_header(p_salary_header_id bigint, p_updated_by bigint)
 RETURNS bigint
 LANGUAGE plpgsql
AS $function$
DECLARE
    v_employee_id bigint;
    v_header payroll.t_employee_salary_headers%ROWTYPE;
    v_draft_status_id bigint;
    v_locked_status_id bigint;
    v_previous_header_id bigint;
    v_previous_effective_from date;
BEGIN
    IF p_salary_header_id IS NULL OR p_salary_header_id <= 0 THEN
        RAISE EXCEPTION 'Invalid Salary Header ID.';
    END IF;

    IF p_updated_by IS NULL OR p_updated_by <= 0 THEN
        RAISE EXCEPTION 'Invalid Updated By user ID.';
    END IF;

    SELECT h.employee_id
    INTO v_employee_id
    FROM payroll.t_employee_salary_headers h
    WHERE h.salary_header_id = p_salary_header_id;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Salary header not found.';
    END IF;

    -- Serialize version changes made by this function for the same employee.
    PERFORM 1
    FROM employee.employee_master em
    WHERE em.employee_id = v_employee_id
    FOR NO KEY UPDATE;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Employee not found.';
    END IF;

    -- Read the draft again after acquiring the locks.
    SELECT h.*
    INTO v_header
    FROM payroll.t_employee_salary_headers h
    WHERE h.salary_header_id = p_salary_header_id
      AND h.employee_id = v_employee_id
    FOR UPDATE;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Salary header not found.';
    END IF;

    SELECT
        (SELECT ss.salary_status_id
         FROM payroll.m_salary_status ss
         WHERE UPPER(ss.code) = 'DRAFT'),
        (SELECT ss.salary_status_id
         FROM payroll.m_salary_status ss
         WHERE UPPER(ss.code) = 'LOCKED')
    INTO v_draft_status_id, v_locked_status_id;

    IF v_draft_status_id IS NULL OR v_locked_status_id IS NULL THEN
        RAISE EXCEPTION 'DRAFT and LOCKED salary statuses must be configured.';
    END IF;

    IF v_header.salary_status_id = v_locked_status_id THEN
        RETURN p_salary_header_id;
    END IF;

    IF v_header.salary_status_id IS DISTINCT FROM v_draft_status_id THEN
        RAISE EXCEPTION 'Only draft salary headers can be locked.';
    END IF;

    IF v_header.effective_from IS NULL
       OR v_header.effective_to < v_header.effective_from THEN
        RAISE EXCEPTION 'The salary version has invalid effective dates.';
    END IF;

    IF NOT EXISTS (
        SELECT 1
        FROM payroll.t_employee_salary_components sc
        WHERE sc.salary_header_id = p_salary_header_id
    ) THEN
        RAISE EXCEPTION 'Add at least one salary component before locking.';
    END IF;

    SELECT h.salary_header_id, h.effective_from
    INTO v_previous_header_id, v_previous_effective_from
    FROM payroll.t_employee_salary_headers h
    WHERE h.employee_id = v_employee_id
      AND h.salary_status_id = v_locked_status_id
    ORDER BY h.effective_from DESC NULLS FIRST, h.salary_header_id DESC
    LIMIT 1;

    IF v_previous_header_id IS NOT NULL THEN
        IF v_previous_effective_from IS NULL
           OR v_header.effective_from <= v_previous_effective_from THEN
            RAISE EXCEPTION
                'The new effective date must be later than the latest locked version.';
        END IF;

        UPDATE payroll.t_employee_salary_headers
        SET effective_to = v_header.effective_from - 1,
            updated_by = p_updated_by,
            updated_on = CURRENT_TIMESTAMP
        WHERE salary_header_id = v_previous_header_id
          AND (effective_to IS NULL OR effective_to >= v_header.effective_from);
    END IF;

    UPDATE payroll.t_employee_salary_headers
    SET salary_status_id = v_locked_status_id,
        updated_by = p_updated_by,
        updated_on = CURRENT_TIMESTAMP
    WHERE salary_header_id = p_salary_header_id;

    RETURN p_salary_header_id;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_revise_pay_matrix(p_level_code text, p_cell_no integer, p_sanctioned_amount numeric, p_effective_from date, p_order_no text, p_is_active boolean)
 RETURNS bigint
 LANGUAGE plpgsql
AS $function$
DECLARE
    v_pay_matrix_id bigint;
    v_level_code text := UPPER(TRIM(COALESCE(p_level_code, '')));
    v_order_no text := TRIM(COALESCE(p_order_no, ''));
BEGIN
    IF v_level_code = '' THEN
        RAISE EXCEPTION 'Pay level code is required.' USING ERRCODE = '22023';
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM payroll.m_pay_levels
        WHERE UPPER(TRIM(level_code)) = v_level_code AND is_active = TRUE
    ) THEN
        RAISE EXCEPTION 'Selected pay level does not exist or is inactive.' USING ERRCODE = '23503';
    END IF;
    IF p_cell_no IS NULL OR p_cell_no <= 0 THEN
        RAISE EXCEPTION 'Cell number must be greater than zero.' USING ERRCODE = '22023';
    END IF;
    IF p_sanctioned_amount IS NULL OR p_sanctioned_amount <= 0 THEN
        RAISE EXCEPTION 'Sanctioned amount must be greater than zero.' USING ERRCODE = '22023';
    END IF;
    IF p_effective_from IS NULL THEN
        RAISE EXCEPTION 'Effective from date is required.' USING ERRCODE = '22023';
    END IF;
    IF v_order_no = '' THEN
        RAISE EXCEPTION 'Sanction order number is required.' USING ERRCODE = '22023';
    END IF;

    UPDATE payroll.m_pay_matrix
    SET effective_to = (p_effective_from - INTERVAL '1 day')::DATE
    WHERE UPPER(TRIM(level_code)) = v_level_code
      AND cell_no = p_cell_no
      AND effective_to IS NULL
      AND effective_from < p_effective_from;

    INSERT INTO payroll.m_pay_matrix (
        level_code,
        cell_no,
        sanctioned_amount,
        effective_from,
        order_no,
        is_active
    )
    VALUES (
        v_level_code,
        p_cell_no,
        ROUND(p_sanctioned_amount, 2),
        p_effective_from,
        v_order_no,
        COALESCE(p_is_active, TRUE)
    )
    RETURNING pay_matrix_id INTO v_pay_matrix_id;

    RETURN v_pay_matrix_id;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_save_salary_header_draft(p_employee_id bigint, p_contract_id bigint, p_effective_from date, p_effective_to date, p_next_increment_date date, p_pay_matrix_id bigint, p_components jsonb, p_created_by bigint)
 RETURNS bigint
 LANGUAGE plpgsql
AS $function$
DECLARE
    v_salary_header_id BIGINT;
    v_salary_status_id BIGINT;
    v_version_no INTEGER;
    v_gross_earnings NUMERIC(14,2) := 0;
    v_total_deductions NUMERIC(14,2) := 0;
    v_net_payable NUMERIC(14,2) := 0;
    v_invalid_component_count INTEGER;
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM employee.employee_contract_details
        WHERE employee_id = p_employee_id
          AND contract_id = p_contract_id
    ) THEN
        RAISE EXCEPTION 'Invalid employee or contract.';
    END IF;

    IF p_effective_to IS NOT NULL AND p_effective_to < p_effective_from THEN
        RAISE EXCEPTION 'Effective To cannot be earlier than Effective From.';
    END IF;

    IF p_next_increment_date IS NOT NULL AND p_next_increment_date < p_effective_from THEN
        RAISE EXCEPTION 'Next Increment Date cannot be earlier than Effective From.';
    END IF;

    IF NOT EXISTS (
        SELECT 1
        FROM payroll.m_pay_matrix
        WHERE pay_matrix_id = p_pay_matrix_id
          AND is_active = TRUE
          AND p_effective_from >= effective_from
          AND (effective_to IS NULL OR p_effective_from <= effective_to)
    ) THEN
        RAISE EXCEPTION 'Invalid or inactive Pay Matrix for the selected effective date.';
    END IF;

    IF p_components IS NULL
       OR jsonb_typeof(p_components) <> 'array'
       OR jsonb_array_length(p_components) = 0 THEN
        RAISE EXCEPTION 'At least one salary component is required.';
    END IF;

    SELECT COUNT(*)
    INTO v_invalid_component_count
    FROM jsonb_array_elements(p_components) j(item)
    LEFT JOIN payroll.m_pay_components pc
      ON pc.component_id = NULLIF(j.item ->> 'componentId', '')::BIGINT
    WHERE pc.component_id IS NULL;

    IF v_invalid_component_count > 0 THEN
        RAISE EXCEPTION 'One or more invalid salary component IDs.';
    END IF;

    SELECT salary_status_id
    INTO v_salary_status_id
    FROM payroll.m_salary_status
    WHERE UPPER(code) = 'DRAFT'
    LIMIT 1;

    IF v_salary_status_id IS NULL THEN
        RAISE EXCEPTION 'Draft salary status is not configured.';
    END IF;

    -- Sync employee_master.pay_matrix_id before trigger verification (Option B)
    UPDATE employee.employee_master
    SET pay_matrix_id = p_pay_matrix_id
    WHERE employee_id = p_employee_id
      AND pay_matrix_id IS DISTINCT FROM p_pay_matrix_id;

    SELECT COALESCE(MAX(version_no), 0) + 1
    INTO v_version_no
    FROM payroll.t_employee_salary_headers
    WHERE employee_id = p_employee_id;

    SELECT
        COALESCE(SUM(CASE WHEN UPPER(ct.code) = 'EARNING' THEN (j.item ->> 'monthlyAmount')::NUMERIC ELSE 0 END), 0),
        COALESCE(SUM(CASE WHEN UPPER(ct.code) = 'DEDUCTION' THEN (j.item ->> 'monthlyAmount')::NUMERIC ELSE 0 END), 0)
    INTO v_gross_earnings, v_total_deductions
    FROM jsonb_array_elements(p_components) j(item)
    JOIN payroll.m_pay_components pc
      ON pc.component_id = (j.item ->> 'componentId')::BIGINT
    JOIN payroll.m_component_types ct
      ON ct.component_type_id = pc.component_type_id;

    v_net_payable := v_gross_earnings - v_total_deductions;

    INSERT INTO payroll.t_employee_salary_headers (
        employee_id, contract_id, version_no, effective_from, effective_to,
        next_increment_date, pay_matrix_id, salary_status_id,
        gross_earnings, total_deductions, net_payable, created_by
    ) VALUES (
        p_employee_id, p_contract_id, v_version_no, p_effective_from, p_effective_to,
        p_next_increment_date, p_pay_matrix_id, v_salary_status_id,
        v_gross_earnings, v_total_deductions, v_net_payable, p_created_by
    )
    RETURNING salary_header_id INTO v_salary_header_id;

    INSERT INTO payroll.t_employee_salary_components (
        salary_header_id, component_id, priority, rule_input, monthly_amount
    )
    SELECT
        v_salary_header_id,
        (j.item ->> 'componentId')::BIGINT,
        (j.item ->> 'priority')::INTEGER,
        j.item ->> 'ruleInput',
        (j.item ->> 'monthlyAmount')::NUMERIC
    FROM jsonb_array_elements(p_components) j(item);

    RETURN v_salary_header_id;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_update_pay_component(p_component_id bigint, p_name text, p_component_type_id bigint, p_calc_type_id bigint, p_calc_priority integer, p_default_value numeric, p_default_base_component_code text, p_default_max_cap numeric, p_default_formula text, p_is_matrix_linked boolean, p_is_prorated boolean, p_is_taxable boolean, p_is_active boolean)
 RETURNS integer
 LANGUAGE plpgsql
AS $function$
DECLARE
    v_component_type_code text;
    v_calc_type_code text;
    v_rows integer;
BEGIN
    SELECT code INTO v_component_type_code
    FROM payroll.m_component_types
    WHERE component_type_id = p_component_type_id AND is_active = TRUE;
    IF NOT FOUND THEN
        RAISE EXCEPTION 'Invalid or inactive Component Type ID.' USING ERRCODE = '23503';
    END IF;

    SELECT code INTO v_calc_type_code
    FROM payroll.m_calculation_types
    WHERE calc_type_id = p_calc_type_id AND is_active = TRUE;
    IF NOT FOUND THEN
        RAISE EXCEPTION 'Invalid or inactive Calculation Type ID.' USING ERRCODE = '23503';
    END IF;

    IF (v_component_type_code = 'EARNING' AND p_calc_priority NOT BETWEEN 1 AND 9)
       OR (v_component_type_code = 'DEDUCTION' AND p_calc_priority NOT BETWEEN 10 AND 89)
       OR (v_component_type_code = 'EMPLOYER_CONTRIB' AND p_calc_priority < 90) THEN
        RAISE EXCEPTION 'Priority must be 1–9 for earnings, 10–89 for deductions, and 90 or higher for employer contributions.' USING ERRCODE = '22023';
    END IF;
    IF p_default_value < 0 OR p_default_max_cap < 0 THEN
        RAISE EXCEPTION 'Default value and maximum cap must be zero or greater.' USING ERRCODE = '22023';
    END IF;

    IF v_calc_type_code = 'FIXED' THEN
        IF (p_is_matrix_linked AND p_default_value IS NOT NULL)
           OR (NOT p_is_matrix_linked AND p_default_value IS NULL)
           OR p_default_base_component_code IS NOT NULL
           OR p_default_formula IS NOT NULL
           OR p_default_max_cap IS NOT NULL THEN
            RAISE EXCEPTION 'Fixed components need an amount unless matrix-linked; percentage, formula, and cap fields are not applicable.' USING ERRCODE = '22023';
        END IF;
    ELSIF v_calc_type_code = 'PERCENTAGE' THEN
        IF p_is_matrix_linked OR p_default_value IS NULL OR NULLIF(TRIM(p_default_base_component_code), '') IS NULL OR p_default_formula IS NOT NULL THEN
            RAISE EXCEPTION 'Percentage components need a percentage and base component code, and cannot be matrix-linked or have a formula.' USING ERRCODE = '22023';
        END IF;
    ELSIF v_calc_type_code = 'FORMULA' THEN
        IF p_is_matrix_linked OR NULLIF(TRIM(p_default_formula), '') IS NULL OR p_default_value IS NOT NULL OR p_default_base_component_code IS NOT NULL THEN
            RAISE EXCEPTION 'Formula components need a formula expression and cannot be matrix-linked or have a default value/base component.' USING ERRCODE = '22023';
        END IF;
    END IF;

    UPDATE payroll.m_pay_components
    SET name = TRIM(p_name),
        component_type_id = p_component_type_id,
        calc_type_id = p_calc_type_id,
        component_type = v_component_type_code,
        calc_type = v_calc_type_code,
        calc_priority = p_calc_priority,
        default_value = CASE WHEN p_is_matrix_linked THEN NULL ELSE p_default_value END,
        default_base_component_code = NULLIF(UPPER(TRIM(p_default_base_component_code)), ''),
        default_max_cap = p_default_max_cap,
        default_formula = NULLIF(TRIM(p_default_formula), ''),
        is_matrix_linked = p_is_matrix_linked,
        is_lop = p_is_prorated,
        is_taxable = p_is_taxable,
        is_active = p_is_active
    WHERE component_id = p_component_id;

    GET DIAGNOSTICS v_rows = ROW_COUNT;
    RETURN v_rows;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_update_pay_matrix(p_pay_matrix_id bigint, p_sanctioned_amount numeric, p_effective_from date, p_effective_to date, p_order_no text, p_is_active boolean)
 RETURNS integer
 LANGUAGE plpgsql
AS $function$
DECLARE
    v_rows integer;
    v_order_no text := TRIM(COALESCE(p_order_no, ''));
BEGIN
    IF p_sanctioned_amount IS NULL OR p_sanctioned_amount <= 0 THEN
        RAISE EXCEPTION 'Sanctioned amount must be greater than zero.' USING ERRCODE = '22023';
    END IF;
    IF p_effective_from IS NULL THEN
        RAISE EXCEPTION 'Effective from date is required.' USING ERRCODE = '22023';
    END IF;
    IF p_effective_to IS NOT NULL AND p_effective_to < p_effective_from THEN
        RAISE EXCEPTION 'Effective to date cannot be earlier than effective from date.' USING ERRCODE = '22023';
    END IF;
    IF v_order_no = '' THEN
        RAISE EXCEPTION 'Sanction order number is required.' USING ERRCODE = '22023';
    END IF;

    UPDATE payroll.m_pay_matrix
    SET sanctioned_amount = ROUND(p_sanctioned_amount, 2),
        effective_from = p_effective_from,
        effective_to = p_effective_to,
        order_no = v_order_no,
        is_active = COALESCE(p_is_active, is_active)
    WHERE pay_matrix_id = p_pay_matrix_id;

    GET DIAGNOSTICS v_rows = ROW_COUNT;
    RETURN v_rows;
END;
$function$
;

CREATE OR REPLACE FUNCTION payroll.fn_update_salary_header_draft(p_salary_header_id bigint, p_effective_from date, p_effective_to date, p_next_increment_date date, p_pay_matrix_id bigint, p_components jsonb, p_updated_by bigint)
 RETURNS bigint
 LANGUAGE plpgsql
AS $function$
DECLARE
    v_employee_id bigint;
    v_status_code text;
    v_gross_earnings numeric(14,2) := 0;
    v_total_deductions numeric(14,2) := 0;
    v_invalid_component_count integer;
BEGIN
    SELECT h.employee_id, UPPER(ss.code)
    INTO v_employee_id, v_status_code
    FROM payroll.t_employee_salary_headers h
    JOIN payroll.m_salary_status ss ON ss.salary_status_id = h.salary_status_id
    WHERE h.salary_header_id = p_salary_header_id;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Salary header not found.';
    END IF;

    IF v_status_code <> 'DRAFT' THEN
        RAISE EXCEPTION 'Only draft salary versions can be modified.';
    END IF;

    IF p_effective_to IS NOT NULL AND p_effective_to < p_effective_from THEN
        RAISE EXCEPTION 'Effective To cannot be earlier than Effective From.';
    END IF;

    IF p_next_increment_date IS NOT NULL AND p_next_increment_date < p_effective_from THEN
        RAISE EXCEPTION 'Next Increment Date cannot be earlier than Effective From.';
    END IF;

    IF NOT EXISTS (
        SELECT 1
        FROM payroll.m_pay_matrix
        WHERE pay_matrix_id = p_pay_matrix_id
          AND is_active = TRUE
          AND p_effective_from >= effective_from
          AND (effective_to IS NULL OR p_effective_from <= effective_to)
    ) THEN
        RAISE EXCEPTION 'Invalid or inactive Pay Matrix for the selected effective date.';
    END IF;

    IF p_components IS NULL
       OR jsonb_typeof(p_components) <> 'array'
       OR jsonb_array_length(p_components) = 0 THEN
        RAISE EXCEPTION 'At least one salary component is required.';
    END IF;

    SELECT COUNT(*)
    INTO v_invalid_component_count
    FROM jsonb_array_elements(p_components) j(item)
    LEFT JOIN payroll.m_pay_components pc
      ON pc.component_id = NULLIF(j.item ->> 'componentId', '')::BIGINT
    WHERE pc.component_id IS NULL;

    IF v_invalid_component_count > 0 THEN
        RAISE EXCEPTION 'One or more invalid salary component IDs.';
    END IF;

    -- Sync employee_master.pay_matrix_id before trigger verification (Option B)
    UPDATE employee.employee_master
    SET pay_matrix_id = p_pay_matrix_id
    WHERE employee_id = v_employee_id
      AND pay_matrix_id IS DISTINCT FROM p_pay_matrix_id;

    SELECT
        COALESCE(SUM(CASE WHEN UPPER(ct.code) = 'EARNING' THEN (j.item ->> 'monthlyAmount')::NUMERIC ELSE 0 END), 0),
        COALESCE(SUM(CASE WHEN UPPER(ct.code) = 'DEDUCTION' THEN (j.item ->> 'monthlyAmount')::NUMERIC ELSE 0 END), 0)
    INTO v_gross_earnings, v_total_deductions
    FROM jsonb_array_elements(p_components) j(item)
    JOIN payroll.m_pay_components pc
      ON pc.component_id = (j.item ->> 'componentId')::BIGINT
    JOIN payroll.m_component_types ct
      ON ct.component_type_id = pc.component_type_id;

    UPDATE payroll.t_employee_salary_headers
    SET effective_from = p_effective_from,
        effective_to = p_effective_to,
        next_increment_date = p_next_increment_date,
        pay_matrix_id = p_pay_matrix_id,
        gross_earnings = v_gross_earnings,
        total_deductions = v_total_deductions,
        net_payable = v_gross_earnings - v_total_deductions,
        updated_by = p_updated_by,
        updated_on = CURRENT_TIMESTAMP
    WHERE salary_header_id = p_salary_header_id;

    DELETE FROM payroll.t_employee_salary_components
    WHERE salary_header_id = p_salary_header_id;

    INSERT INTO payroll.t_employee_salary_components (
        salary_header_id, component_id, priority, rule_input, monthly_amount
    )
    SELECT p_salary_header_id, c."componentId", c.priority, c."ruleInput", c."monthlyAmount"
    FROM jsonb_to_recordset(p_components) AS c(
        "componentId" bigint, priority integer, "ruleInput" text, "monthlyAmount" numeric
    );

    RETURN p_salary_header_id;
END;
$function$
;

COMMIT;
