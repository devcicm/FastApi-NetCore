-- CPanel Database Schema
-- SQLite for lightweight persistence

-- Tenants table
CREATE TABLE IF NOT EXISTS tenants (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    email TEXT NOT NULL,
    plan_type TEXT DEFAULT 'Personal',
    status TEXT DEFAULT 'Active',
    rate_limit INTEGER DEFAULT 1000,
    max_api_keys INTEGER DEFAULT 10,
    active_api_keys INTEGER DEFAULT 0,
    total_requests INTEGER DEFAULT 0,
    created_at TEXT NOT NULL,
    updated_at TEXT NOT NULL,
    last_activity_at TEXT
);

CREATE INDEX IF NOT EXISTS idx_tenants_status ON tenants(status);
CREATE INDEX IF NOT EXISTS idx_tenants_email ON tenants(email);

-- Contracts table
CREATE TABLE IF NOT EXISTS contracts (
    id TEXT PRIMARY KEY,
    tenant_id TEXT NOT NULL,
    contract_type TEXT DEFAULT 'Standard',
    status TEXT DEFAULT 'Active',
    max_requests_per_day INTEGER DEFAULT 10000,
    used_requests_today INTEGER DEFAULT 0,
    price_per_request REAL DEFAULT 0.0001,
    billing_cycle TEXT DEFAULT 'Monthly',
    start_date TEXT NOT NULL,
    end_date TEXT,
    total_cost REAL DEFAULT 0,
    created_at TEXT NOT NULL,
    updated_at TEXT NOT NULL,
    FOREIGN KEY (tenant_id) REFERENCES tenants(id)
);

CREATE INDEX IF NOT EXISTS idx_contracts_tenant ON contracts(tenant_id);
CREATE INDEX IF NOT EXISTS idx_contracts_status ON contracts(status);

-- API Keys table
CREATE TABLE IF NOT EXISTS api_keys (
    id TEXT PRIMARY KEY,
    tenant_id TEXT NOT NULL,
    key_hash TEXT NOT NULL UNIQUE,
    name TEXT NOT NULL,
    status TEXT DEFAULT 'Active',
    created_at TEXT NOT NULL,
    expires_at TEXT,
    last_used_at TEXT,
    FOREIGN KEY (tenant_id) REFERENCES tenants(id)
);

CREATE INDEX IF NOT EXISTS idx_api_keys_tenant ON api_keys(tenant_id);
CREATE INDEX IF NOT EXISTS idx_api_keys_hash ON api_keys(key_hash);

-- WAF Blocked IPs table
CREATE TABLE IF NOT EXISTS waf_blocked_ips (
    ip TEXT PRIMARY KEY,
    blocked_at TEXT NOT NULL,
    blocked_until TEXT NOT NULL,
    reason TEXT,
    blocked_by TEXT DEFAULT 'system'
);

CREATE INDEX IF NOT EXISTS idx_waf_blocked_until ON waf_blocked_ips(blocked_until);

-- WAF Violations log
CREATE TABLE IF NOT EXISTS waf_violations (
    id TEXT PRIMARY KEY,
    timestamp TEXT NOT NULL,
    ip TEXT NOT NULL,
    violation_type TEXT NOT NULL,
    request_path TEXT,
    request_body TEXT,
    blocked INTEGER DEFAULT 0
);

CREATE INDEX IF NOT EXISTS idx_waf_violations_timestamp ON waf_violations(timestamp);
CREATE INDEX IF NOT EXISTS idx_waf_violations_ip ON waf_violations(ip);
CREATE INDEX IF NOT EXISTS idx_waf_violations_type ON waf_violations(violation_type);

-- Change History table
CREATE TABLE IF NOT EXISTS change_history (
    change_id TEXT PRIMARY KEY,
    section TEXT NOT NULL,
    old_value TEXT,
    new_value TEXT,
    changed_by TEXT NOT NULL,
    timestamp TEXT NOT NULL,
    reason TEXT
);

CREATE INDEX IF NOT EXISTS idx_change_history_section ON change_history(section);
CREATE INDEX IF NOT EXISTS idx_change_history_timestamp ON change_history(timestamp);

-- Notifications log
CREATE TABLE IF NOT EXISTS notifications (
    id TEXT PRIMARY KEY,
    type TEXT NOT NULL,
    title TEXT NOT NULL,
    body TEXT,
    severity TEXT NOT NULL,
    timestamp TEXT NOT NULL,
    tenant_id TEXT,
    contract_id TEXT,
    metadata TEXT
);

CREATE INDEX IF NOT EXISTS idx_notifications_timestamp ON notifications(timestamp);
CREATE INDEX IF NOT EXISTS idx_notifications_type ON notifications(type);
CREATE INDEX IF NOT EXISTS idx_notifications_tenant ON notifications(tenant_id);

-- User Sessions table (for JWT refresh tokens)
CREATE TABLE IF NOT EXISTS user_sessions (
    user_id TEXT NOT NULL,
    session_id TEXT PRIMARY KEY,
    refresh_token_hash TEXT NOT NULL,
    created_at TEXT NOT NULL,
    expires_at TEXT NOT NULL,
    ip_address TEXT,
    user_agent TEXT
);

CREATE INDEX IF NOT EXISTS idx_sessions_user ON user_sessions(user_id);
CREATE INDEX IF NOT EXISTS idx_sessions_expires ON user_sessions(expires_at);

-- Rate Limiting counters (for sliding window)
CREATE TABLE IF NOT EXISTS rate_limit_counters (
    key TEXT PRIMARY KEY,
    window_start TEXT NOT NULL,
    request_count INTEGER DEFAULT 0
);

CREATE INDEX IF NOT EXISTS idx_rate_limit_window ON rate_limit_counters(window_start);

-- Audit Log
CREATE TABLE IF NOT EXISTS audit_log (
    id TEXT PRIMARY KEY,
    timestamp TEXT NOT NULL,
    user_id TEXT,
    action TEXT NOT NULL,
    resource_type TEXT NOT NULL,
    resource_id TEXT,
    details TEXT,
    ip_address TEXT
);

CREATE INDEX IF NOT EXISTS idx_audit_timestamp ON audit_log(timestamp);
CREATE INDEX IF NOT EXISTS idx_audit_user ON audit_log(user_id);

-- Stored procedures / triggers for automatic updates

-- Trigger to update tenant's updated_at on contract changes
CREATE TRIGGER IF NOT EXISTS contract_updated_at
AFTER UPDATE ON contracts
BEGIN
    UPDATE contracts SET updated_at = datetime('now') WHERE id = NEW.id;
END;

-- Trigger to update tenant's last_activity_at on API key usage
CREATE TRIGGER IF NOT EXISTS api_key_used
AFTER UPDATE ON api_keys
WHEN NEW.last_used_at IS NOT NULL
BEGIN
    UPDATE tenants SET last_activity_at = datetime('now') WHERE id = NEW.tenant_id;
END;

-- Cleanup old expired sessions (run periodically)
-- DELETE FROM user_sessions WHERE expires_at < datetime('now');

-- Cleanup old rate limit counters (older than 1 hour)
-- DELETE FROM rate_limit_counters WHERE window_start < datetime('now', '-1 hour');
