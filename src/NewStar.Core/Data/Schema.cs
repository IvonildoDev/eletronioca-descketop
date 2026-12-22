namespace NewStar.Core.Data;

/// <summary>Esquema SQLite. Datas em texto "yyyy-MM-dd HH:mm:ss" (hora local), dinheiro em REAL arredondado em 2 casas.</summary>
internal static class Schema
{
    public const int Version = 2;

    /// <summary>Foto de perfil do usuário (PNG 128x128).</summary>
    public const string V2 = "ALTER TABLE users ADD COLUMN avatar BLOB;";

    public const string V1 = """
    CREATE TABLE users (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        name TEXT NOT NULL,
        email TEXT NOT NULL UNIQUE COLLATE NOCASE,
        password_hash TEXT NOT NULL,
        role TEXT NOT NULL CHECK (role IN ('admin','atendente','tecnico')),
        active INTEGER NOT NULL DEFAULT 1,
        must_change_password INTEGER NOT NULL DEFAULT 0,
        created_at TEXT NOT NULL DEFAULT (datetime('now','localtime')),
        updated_at TEXT NOT NULL DEFAULT (datetime('now','localtime'))
    );

    CREATE TABLE technicians (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        user_id INTEGER UNIQUE REFERENCES users(id) ON DELETE SET NULL,
        name TEXT NOT NULL,
        phone TEXT,
        email TEXT,
        specialty TEXT NOT NULL DEFAULT 'Geral'
            CHECK (specialty IN ('Televisores','Micro-ondas','Linha Branca','Linha Marrom','Geral')),
        commission_rate REAL NOT NULL DEFAULT 0 CHECK (commission_rate >= 0 AND commission_rate <= 100),
        active INTEGER NOT NULL DEFAULT 1,
        created_at TEXT NOT NULL DEFAULT (datetime('now','localtime')),
        updated_at TEXT NOT NULL DEFAULT (datetime('now','localtime'))
    );

    CREATE TABLE customers (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        person_type TEXT NOT NULL CHECK (person_type IN ('PF','PJ')),
        name TEXT NOT NULL,
        trade_name TEXT,
        document TEXT,
        phone TEXT NOT NULL,
        secondary_phone TEXT,
        email TEXT,
        zip_code TEXT,
        street TEXT,
        number TEXT,
        complement TEXT,
        neighborhood TEXT,
        city TEXT,
        state TEXT,
        notes TEXT,
        created_at TEXT NOT NULL DEFAULT (datetime('now','localtime')),
        updated_at TEXT NOT NULL DEFAULT (datetime('now','localtime'))
    );
    CREATE UNIQUE INDEX idx_customers_document ON customers(document) WHERE document IS NOT NULL;
    CREATE INDEX idx_customers_name ON customers(name COLLATE NOCASE);

    CREATE TABLE equipments (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        customer_id INTEGER NOT NULL REFERENCES customers(id) ON DELETE RESTRICT,
        category TEXT NOT NULL CHECK (category IN ('TV','Micro-ondas','Linha Branca','Linha Marrom')),
        subtype TEXT NOT NULL DEFAULT 'Outro',
        brand TEXT NOT NULL,
        model TEXT NOT NULL,
        serial_number TEXT,
        barcode TEXT,
        voltage TEXT DEFAULT 'Bivolt' CHECK (voltage IN ('110V','220V','Bivolt','N/A')),
        reported_defect TEXT NOT NULL,
        accessories TEXT,
        entry_condition TEXT,
        notes TEXT,
        created_at TEXT NOT NULL DEFAULT (datetime('now','localtime')),
        updated_at TEXT NOT NULL DEFAULT (datetime('now','localtime'))
    );
    CREATE INDEX idx_equipments_customer ON equipments(customer_id);
    CREATE INDEX idx_equipments_barcode ON equipments(barcode);

    CREATE TABLE service_orders (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        os_number TEXT UNIQUE,
        customer_id INTEGER NOT NULL REFERENCES customers(id) ON DELETE RESTRICT,
        equipment_id INTEGER NOT NULL REFERENCES equipments(id) ON DELETE RESTRICT,
        technician_id INTEGER REFERENCES technicians(id) ON DELETE SET NULL,
        opened_by INTEGER REFERENCES users(id) ON DELETE SET NULL,
        status TEXT NOT NULL DEFAULT 'Aguardando diagnóstico' CHECK (status IN (
            'Aguardando diagnóstico','Aguardando orçamento','Aguardando aprovação','Em reparo',
            'Aguardando peça','Finalizado','Entregue','Cancelado')),
        priority TEXT NOT NULL DEFAULT 'Normal' CHECK (priority IN ('Baixa','Normal','Alta','Urgente')),
        reported_defect TEXT NOT NULL,
        technical_diagnosis TEXT,
        solution_applied TEXT,
        internal_notes TEXT,
        labor_cost REAL NOT NULL DEFAULT 0 CHECK (labor_cost >= 0),
        parts_cost REAL NOT NULL DEFAULT 0 CHECK (parts_cost >= 0),
        parts_extra_cost REAL NOT NULL DEFAULT 0 CHECK (parts_extra_cost >= 0),
        discount REAL NOT NULL DEFAULT 0 CHECK (discount >= 0),
        total_cost REAL NOT NULL DEFAULT 0 CHECK (total_cost >= 0),
        budget_approved INTEGER NOT NULL DEFAULT 0,
        budget_approved_at TEXT,
        budget_notes TEXT,
        estimated_deadline TEXT,
        finished_at TEXT,
        delivered_at TEXT,
        warranty_days INTEGER NOT NULL DEFAULT 90 CHECK (warranty_days >= 0),
        warranty_expires_at TEXT,
        is_warranty_return INTEGER NOT NULL DEFAULT 0,
        parent_os_id INTEGER REFERENCES service_orders(id) ON DELETE SET NULL,
        contacted_at TEXT,
        contacted_by INTEGER REFERENCES users(id) ON DELETE SET NULL,
        contact_reached INTEGER,
        contact_notes TEXT,
        returned_at TEXT,
        created_at TEXT NOT NULL DEFAULT (datetime('now','localtime')),
        updated_at TEXT NOT NULL DEFAULT (datetime('now','localtime'))
    );
    CREATE INDEX idx_os_customer ON service_orders(customer_id);
    CREATE INDEX idx_os_equipment ON service_orders(equipment_id);
    CREATE INDEX idx_os_technician ON service_orders(technician_id);
    CREATE INDEX idx_os_status ON service_orders(status);

    CREATE TABLE equipment_photos (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        equipment_id INTEGER NOT NULL REFERENCES equipments(id) ON DELETE CASCADE,
        service_order_id INTEGER REFERENCES service_orders(id) ON DELETE SET NULL,
        photo_type TEXT NOT NULL CHECK (photo_type IN ('entrada','saida')),
        file_name TEXT NOT NULL,
        file_path TEXT NOT NULL,
        caption TEXT,
        uploaded_by INTEGER REFERENCES users(id) ON DELETE SET NULL,
        created_at TEXT NOT NULL DEFAULT (datetime('now','localtime'))
    );

    CREATE TABLE service_order_status_history (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        service_order_id INTEGER NOT NULL REFERENCES service_orders(id) ON DELETE CASCADE,
        previous_status TEXT,
        new_status TEXT NOT NULL,
        notes TEXT,
        changed_by INTEGER REFERENCES users(id) ON DELETE SET NULL,
        created_at TEXT NOT NULL DEFAULT (datetime('now','localtime'))
    );

    CREATE TABLE parts (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        sku TEXT NOT NULL UNIQUE,
        barcode TEXT,
        name TEXT NOT NULL,
        description TEXT,
        category TEXT NOT NULL DEFAULT 'Geral',
        compatible_equipments TEXT,
        cost_price REAL NOT NULL DEFAULT 0 CHECK (cost_price >= 0),
        sale_price REAL NOT NULL DEFAULT 0 CHECK (sale_price >= 0),
        stock_quantity INTEGER NOT NULL DEFAULT 0 CHECK (stock_quantity >= 0),
        min_stock INTEGER NOT NULL DEFAULT 2 CHECK (min_stock >= 0),
        unit TEXT NOT NULL DEFAULT 'UN',
        location TEXT,
        active INTEGER NOT NULL DEFAULT 1,
        created_at TEXT NOT NULL DEFAULT (datetime('now','localtime')),
        updated_at TEXT NOT NULL DEFAULT (datetime('now','localtime'))
    );
    CREATE UNIQUE INDEX idx_parts_barcode ON parts(barcode) WHERE barcode IS NOT NULL;

    CREATE TABLE service_order_parts (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        service_order_id INTEGER NOT NULL REFERENCES service_orders(id) ON DELETE CASCADE,
        part_id INTEGER NOT NULL REFERENCES parts(id) ON DELETE RESTRICT,
        quantity INTEGER NOT NULL CHECK (quantity > 0),
        unit_price REAL NOT NULL CHECK (unit_price >= 0),
        total_price REAL NOT NULL CHECK (total_price >= 0),
        added_by INTEGER REFERENCES users(id) ON DELETE SET NULL,
        created_at TEXT NOT NULL DEFAULT (datetime('now','localtime'))
    );
    CREATE INDEX idx_os_parts_os ON service_order_parts(service_order_id);

    CREATE TABLE stock_movements (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        part_id INTEGER NOT NULL REFERENCES parts(id) ON DELETE CASCADE,
        service_order_id INTEGER REFERENCES service_orders(id) ON DELETE SET NULL,
        movement_type TEXT NOT NULL CHECK (movement_type IN ('entrada','saida','ajuste','estorno')),
        quantity INTEGER NOT NULL CHECK (quantity > 0),
        previous_quantity INTEGER NOT NULL,
        new_quantity INTEGER NOT NULL,
        unit_cost REAL DEFAULT 0,
        reason TEXT,
        created_by INTEGER REFERENCES users(id) ON DELETE SET NULL,
        created_at TEXT NOT NULL DEFAULT (datetime('now','localtime'))
    );
    CREATE INDEX idx_stock_part ON stock_movements(part_id);

    CREATE TABLE accounts_receivable (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        service_order_id INTEGER NOT NULL REFERENCES service_orders(id) ON DELETE RESTRICT,
        customer_id INTEGER NOT NULL REFERENCES customers(id) ON DELETE RESTRICT,
        description TEXT NOT NULL,
        amount REAL NOT NULL CHECK (amount >= 0),
        paid_amount REAL NOT NULL DEFAULT 0 CHECK (paid_amount >= 0),
        payment_method TEXT,
        status TEXT NOT NULL DEFAULT 'Pendente' CHECK (status IN ('Pendente','Parcial','Pago','Cancelado')),
        due_date TEXT NOT NULL,
        paid_at TEXT,
        installments INTEGER NOT NULL DEFAULT 1 CHECK (installments >= 1),
        notes TEXT,
        created_by INTEGER REFERENCES users(id) ON DELETE SET NULL,
        created_at TEXT NOT NULL DEFAULT (datetime('now','localtime')),
        updated_at TEXT NOT NULL DEFAULT (datetime('now','localtime'))
    );
    CREATE INDEX idx_ar_status ON accounts_receivable(status);
    CREATE INDEX idx_ar_os ON accounts_receivable(service_order_id);

    CREATE TABLE cash_sessions (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        opened_by INTEGER REFERENCES users(id) ON DELETE SET NULL,
        opened_at TEXT NOT NULL DEFAULT (datetime('now','localtime')),
        opening_amount REAL NOT NULL CHECK (opening_amount >= 0),
        closed_by INTEGER REFERENCES users(id) ON DELETE SET NULL,
        closed_at TEXT,
        expected_cash REAL,
        counted_cash REAL CHECK (counted_cash >= 0),
        notes TEXT
    );
    CREATE UNIQUE INDEX idx_cash_sessions_open ON cash_sessions((1)) WHERE closed_at IS NULL;

    CREATE TABLE cash_movements (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        session_id INTEGER NOT NULL REFERENCES cash_sessions(id) ON DELETE CASCADE,
        type TEXT NOT NULL CHECK (type IN ('sangria','suprimento')),
        amount REAL NOT NULL CHECK (amount > 0),
        reason TEXT NOT NULL,
        created_by INTEGER REFERENCES users(id) ON DELETE SET NULL,
        created_at TEXT NOT NULL DEFAULT (datetime('now','localtime'))
    );

    CREATE TABLE payments (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        receivable_id INTEGER NOT NULL REFERENCES accounts_receivable(id) ON DELETE CASCADE,
        service_order_id INTEGER NOT NULL REFERENCES service_orders(id) ON DELETE CASCADE,
        amount REAL NOT NULL CHECK (amount > 0),
        charged_total REAL NOT NULL CHECK (charged_total > 0),
        payment_method TEXT NOT NULL,
        installments INTEGER NOT NULL DEFAULT 1 CHECK (installments >= 1),
        cash_session_id INTEGER REFERENCES cash_sessions(id) ON DELETE SET NULL,
        created_by INTEGER REFERENCES users(id) ON DELETE SET NULL,
        created_at TEXT NOT NULL DEFAULT (datetime('now','localtime'))
    );
    CREATE INDEX idx_payments_session ON payments(cash_session_id);

    CREATE TABLE warranty_claims (
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        service_order_id INTEGER NOT NULL REFERENCES service_orders(id) ON DELETE RESTRICT,
        equipment_id INTEGER NOT NULL REFERENCES equipments(id) ON DELETE RESTRICT,
        customer_id INTEGER NOT NULL REFERENCES customers(id) ON DELETE RESTRICT,
        technician_id INTEGER REFERENCES technicians(id) ON DELETE SET NULL,
        claim_date TEXT NOT NULL DEFAULT (date('now','localtime')),
        reported_issue TEXT NOT NULL,
        resolution TEXT,
        status TEXT NOT NULL DEFAULT 'Aberta' CHECK (status IN ('Aberta','Em análise','Procedente','Improcedente','Concluída')),
        created_by INTEGER REFERENCES users(id) ON DELETE SET NULL,
        created_at TEXT NOT NULL DEFAULT (datetime('now','localtime')),
        updated_at TEXT NOT NULL DEFAULT (datetime('now','localtime'))
    );

    CREATE TABLE settings (
        key TEXT PRIMARY KEY,
        value TEXT
    );
    """;
}
