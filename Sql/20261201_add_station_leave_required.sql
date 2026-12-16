-- Add station_leave_required column to leave.employee_leave (defaults to false / No)
ALTER TABLE leave.employee_leave
ADD COLUMN IF NOT EXISTS station_leave_required boolean NOT NULL DEFAULT false;
