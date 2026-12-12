ALTER TABLE customers ADD COLUMN phone TEXT NOT NULL DEFAULT '';
ALTER TABLE customers ADD COLUMN email TEXT NOT NULL DEFAULT '';
ALTER TABLE customers ADD COLUMN business_type TEXT NOT NULL DEFAULT '';
ALTER TABLE customers ADD COLUMN region TEXT NOT NULL DEFAULT '';
ALTER TABLE customers ADD COLUMN notes TEXT NOT NULL DEFAULT '';
ALTER TABLE licenses ADD COLUMN kind TEXT NOT NULL DEFAULT 'perpetual' CHECK(kind IN ('perpetual','trial'));
ALTER TABLE licenses ADD COLUMN expires_at TEXT;
ALTER TABLE licenses ADD COLUMN purchased_at TEXT;
ALTER TABLE licenses ADD COLUMN notes TEXT NOT NULL DEFAULT '';
ALTER TABLE licenses ADD COLUMN modules TEXT;
ALTER TABLE licenses ADD COLUMN revoked_at TEXT;
ALTER TABLE activations ADD COLUMN last_mode TEXT NOT NULL DEFAULT 'online';
ALTER TABLE transfers ADD COLUMN reason TEXT NOT NULL DEFAULT '';
ALTER TABLE transfers ADD COLUMN approved_by TEXT;
ALTER TABLE transfers ADD COLUMN approved_at TEXT;
ALTER TABLE transfers ADD COLUMN replacement_device TEXT;
CREATE TABLE offline_requests(
 id TEXT PRIMARY KEY, license_id TEXT NOT NULL REFERENCES licenses(id),
 activation_id TEXT NOT NULL REFERENCES activations(id), device TEXT NOT NULL,
 nonce_hash TEXT NOT NULL UNIQUE, request_hash TEXT NOT NULL, created TEXT NOT NULL
);
CREATE TABLE administrators(
 subject TEXT PRIMARY KEY, email TEXT NOT NULL, role TEXT NOT NULL DEFAULT 'superadmin' CHECK(role='superadmin'),
 created TEXT NOT NULL, last_login TEXT NOT NULL
);
CREATE TABLE signing_keys(
 id TEXT PRIMARY KEY, public_key TEXT NOT NULL, created TEXT NOT NULL,
 status TEXT NOT NULL DEFAULT 'active' CHECK(status IN ('active','verification-only'))
);
CREATE TABLE admin_sessions(id TEXT PRIMARY KEY,subject TEXT NOT NULL REFERENCES administrators(subject),expires TEXT NOT NULL,revoked INTEGER NOT NULL DEFAULT 0);
CREATE INDEX admin_sessions_expiry ON admin_sessions(expires);
CREATE INDEX licenses_customer ON licenses(customer_id);
CREATE INDEX transfers_created ON transfers(created);
CREATE INDEX audit_created ON audit(created);
CREATE INDEX rate_limits_expires ON rate_limits(expires);
CREATE TRIGGER licensing_device_insert BEFORE INSERT ON activations BEGIN
 SELECT RAISE(ABORT,'LICENSE_UNAVAILABLE') WHERE NOT EXISTS(SELECT 1 FROM licenses WHERE id=NEW.license_id AND status='active' AND revoked_at IS NULL);
END;
CREATE TRIGGER licensing_device_enable BEFORE UPDATE OF status ON activations WHEN NEW.status='active' BEGIN
 SELECT RAISE(ABORT,'LICENSE_UNAVAILABLE') WHERE NOT EXISTS(SELECT 1 FROM licenses WHERE id=NEW.license_id AND status='active' AND revoked_at IS NULL);
END;
CREATE TRIGGER licensing_seat_reduction BEFORE UPDATE OF seats ON licenses BEGIN
 SELECT RAISE(ABORT,'SEATS_IN_USE') WHERE NEW.seats<(SELECT count(*) FROM activations WHERE license_id=NEW.id AND status='active');
END;
