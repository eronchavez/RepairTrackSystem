-- ===== CUSTOMERS: one row per shop client =====
CREATE TABLE customers (
    customer_id SERIAL PRIMARY KEY,        -- auto-numbering ID (1, 2, 3...), so every customer is unique
    full_name   VARCHAR(100) NOT NULL,     -- name is required (business rule), max 100 characters
    phone       VARCHAR(45),               -- text, not number, so leading 0 and dashes are kept
    address     TEXT                       -- free text, can be long
);

-- ===== DEVICES: one row per device owned by a customer =====
CREATE TABLE devices (
    device_id     SERIAL PRIMARY KEY,                               -- auto-numbering ID
    customer_id   INTEGER NOT NULL REFERENCES customers(customer_id), -- FK: every device must belong to a real customer
    device_type   VARCHAR(45) NOT NULL,                             -- e.g. Laptop, Phone
    brand         VARCHAR(45),                                      -- e.g. Lenovo
    serial_number VARCHAR(45) NOT NULL,                             -- required (business rule), used for searching
    password      VARCHAR(45)                                       -- plain text on purpose (numbers or text both fit)
);

-- ===== JOB_ORDERS: one row per repair job =====
CREATE TABLE job_orders (
    job_id            SERIAL PRIMARY KEY,                           -- auto-numbering ID (used for JO-2026-0148 display)
    device_id         INTEGER NOT NULL REFERENCES devices(device_id), -- FK: a job must belong to a real device
    issue_description TEXT NOT NULL,                                -- required (business rule)
    status            VARCHAR(45) NOT NULL DEFAULT 'Received',      -- new jobs start as Received
    date_received     TIMESTAMP NOT NULL DEFAULT NOW(),             -- date AND time the device came in
    date_released     TIMESTAMP,                                    -- empty (NULL) until status becomes Completed
    total_cost        NUMERIC(10,2) NOT NULL DEFAULT 0,             -- money with 2 decimals, e.g. 1500.00
    CONSTRAINT chk_job_status CHECK (status IN ('Received', 'In Repair', 'Ready for Pickup', 'Completed')), -- DB rejects any other status text
    CONSTRAINT chk_job_cost CHECK (total_cost >= 0)                 -- cost can never be negative
);

-- ===== JOB_STATUS_HISTORY: one row every time a job's status changes =====
CREATE TABLE job_status_history (
    history_id SERIAL PRIMARY KEY,                                  -- auto-numbering ID
    job_id     INTEGER NOT NULL REFERENCES job_orders(job_id),      -- FK: which job this change belongs to
    status     VARCHAR(45) NOT NULL,                                -- the status the job changed TO
    changed_at TIMESTAMP NOT NULL DEFAULT NOW()                     -- date and time of the change
);

-- ===== PAYMENTS: one row per payment made for a job =====
CREATE TABLE payments (
    payment_id  SERIAL PRIMARY KEY,                                 -- auto-numbering ID
    job_id      INTEGER NOT NULL REFERENCES job_orders(job_id),     -- FK: which job was paid for
    amount_paid NUMERIC(10,2) NOT NULL,                             -- money with 2 decimals
    payment_date DATE NOT NULL DEFAULT CURRENT_DATE,                -- date only (no time needed)
    CONSTRAINT chk_payment_amount CHECK (amount_paid > 0)           -- amounts must be positive (business rule)
);

-- ===== INDEXES: make searching fast (search bar needs these) =====
CREATE INDEX idx_customers_full_name   ON customers (full_name);    -- fast search by customer name
CREATE INDEX idx_customers_phone       ON customers (phone);        -- fast search by phone
CREATE INDEX idx_devices_serial_number ON devices (serial_number);  -- fast search by serial number








-- ===== DEMO DATA: fake values only, safe to share =====
INSERT INTO customers (full_name, phone, address) VALUES
    ('Demo Customer One',   '000-000-0001', '1 Demo Street, Sample City'),  -- customer 1
    ('Demo Customer Two',   '000-000-0002', '2 Demo Street, Sample City'),  -- customer 2
    ('Demo Customer Three', '000-000-0003', '3 Demo Street, Sample City');  -- customer 3

INSERT INTO devices (customer_id, device_type, brand, serial_number, password) VALUES
    (1, 'Laptop', 'DemoBrand', 'DEMO-SN-0001', 'demo-pass-01'),
    (2, 'Laptop', 'DemoBrand', 'DEMO-SN-0002', 'demo-pass-02'),
    (3, 'Laptop', 'DemoBrand', 'DEMO-SN-0003', NULL);

-- Three sample jobs (IDs become 1, 2, 3), each linked to a device by device_id
INSERT INTO job_orders (device_id, issue_description, status, date_received, date_released, total_cost) VALUES
    (1, 'Overheating and shuts down after 10 minutes', 'In Repair',        '2026-10-20 09:30', NULL,               1500.00), -- job 1: still being repaired
    (2, 'Battery not charging',                        'Completed',        '2026-10-15 14:00', '2026-10-18 16:45', 4850.00), -- job 2: finished and picked up
    (3, 'Screen flickering',                           'Received',         '2026-10-24 11:15', NULL,               2200.00); -- job 3: just arrived

-- Status history rows so each job has a timeline
INSERT INTO job_status_history (job_id, status, changed_at) VALUES
    (1, 'Received',         '2026-10-20 09:30'),  -- job 1 arrived
    (1, 'In Repair',        '2026-10-21 10:00'),  -- job 1 moved forward
    (2, 'Received',         '2026-10-15 14:00'),  -- job 2 arrived
    (2, 'In Repair',        '2026-10-16 09:00'),  -- job 2 moved forward
    (2, 'Ready for Pickup', '2026-10-17 15:30'),  -- job 2 moved forward
    (2, 'Completed',        '2026-10-18 16:45'),  -- job 2 picked up (matches date_released)
    (3, 'Received',         '2026-10-24 11:15');  -- job 3 arrived

-- Payments: job 1 partly paid, job 2 fully paid, job 3 unpaid
INSERT INTO payments (job_id, amount_paid, payment_date) VALUES
    (1, 500.00,  '2026-10-21'),  -- job 1: partial payment, balance 1000.00
    (2, 4850.00, '2026-10-18');  -- job 2: fully paid, balance 0.00



SELECT table_name
FROM information_schema.tables
WHERE table_schema = 'public'
ORDER BY table_name;

SELECT 'customers' AS tbl, COUNT(*) FROM customers
UNION ALL SELECT 'devices', COUNT(*) FROM devices
UNION ALL SELECT 'job_orders', COUNT(*) FROM job_orders
UNION ALL SELECT 'job_status_history', COUNT(*) FROM job_status_history
UNION ALL SELECT 'payments', COUNT(*) FROM payments;

SELECT * FROM customers;