CREATE TABLE empresa_gestion_documental (ID_EMPRESA INT NOT NULL PRIMARY KEY, ESTADO_EMPRESA INT NOT NULL) ENGINE=InnoDB;
CREATE TABLE gestor_modulos (ID_MODULO INT NOT NULL PRIMARY KEY, EMPRESA_GESTION_DOCUMENTAL_ID_EMPRESA INT NOT NULL,
    TIPO_MODULO VARCHAR(80) NOT NULL, defaultDbAlias VARCHAR(10) NOT NULL, ESTADO_MODULO INT NOT NULL) ENGINE=InnoDB;
CREATE TABLE remit_dest_interno (
    id_Remit_Dest_Int INT UNSIGNED NOT NULL PRIMARY KEY,
    EMPRESA_GESTION_DOCUMENTAL_ID_EMPRESA INT NOT NULL,
    Estado_Usuario INT NOT NULL,
    fecha_limite_acceso DATE NULL
) ENGINE=InnoDB;
CREATE TABLE usuario_workflow (idU_suario INT UNSIGNED NOT NULL PRIMARY KEY, Relacion_Gestion INT UNSIGNED NOT NULL,
    ESTADO_USUARIO INT NOT NULL, fecha_limite_acceso DATE NULL) ENGINE=InnoDB;
CREATE TABLE usuarios_da (Clave_Usuario INT UNSIGNED NOT NULL PRIMARY KEY, Relacion_Gestion INT UNSIGNED NOT NULL,
    EstadoUsuario INT NOT NULL, Estado_Usuario INT NOT NULL, fecha_limite_acceso DATE NULL) ENGINE=InnoDB;
CREATE TABLE usuario_radicador (id_usuario INT UNSIGNED NOT NULL PRIMARY KEY, Relacion_Gestion INT UNSIGNED NOT NULL) ENGINE=InnoDB;

-- SCRUM-508. Ejecutar primero en un entorno de fixtures autorizado.
-- Requiere remit_dest_interno InnoDB e id_Remit_Dest_Int INT UNSIGNED.
-- Sin IF NOT EXISTS: un esquema divergente debe inspeccionarse, no ocultarse.
CREATE TABLE ra_usuario_preferencia_sidebar (
    usuario_gestion_id INT UNSIGNED NOT NULL,
    sidebar_color VARCHAR(16) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    sidebar_pattern VARCHAR(16) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    revision INT NOT NULL,
    created_at DATETIME NOT NULL,
    updated_at DATETIME NOT NULL,
    PRIMARY KEY (usuario_gestion_id),
    CONSTRAINT fk_ra_usuario_preferencia_sidebar_usuario
        FOREIGN KEY (usuario_gestion_id)
        REFERENCES remit_dest_interno (id_Remit_Dest_Int)
        ON DELETE RESTRICT ON UPDATE RESTRICT
) ENGINE=InnoDB;
