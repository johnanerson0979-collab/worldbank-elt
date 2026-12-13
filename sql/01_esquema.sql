USE worldbank_elt;

CREATE TABLE IF NOT EXISTS corridas_auditoria (
    id                  BIGINT AUTO_INCREMENT PRIMARY KEY,
    fecha_inicio        DATETIME NOT NULL,
    fecha_fin           DATETIME NULL,
    estado              VARCHAR(20) NOT NULL,
    filas_extraidas     INT NOT NULL DEFAULT 0,
    filas_cargadas      INT NOT NULL DEFAULT 0,
    filas_con_nulos     INT NOT NULL DEFAULT 0,
    duracion_segundos   DECIMAL(10,2) NULL,
    mensaje_error       TEXT NULL,
    INDEX idx_corridas_inicio (fecha_inicio),
    INDEX idx_corridas_estado (estado)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS paises (
    codigo_iso3     CHAR(3) PRIMARY KEY,
    nombre          VARCHAR(150) NOT NULL,
    region          VARCHAR(100) NULL,
    es_agregado     TINYINT(1) NOT NULL DEFAULT 0,
    INDEX idx_paises_agregado (es_agregado)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS stg_indicadores (
    id                  BIGINT AUTO_INCREMENT PRIMARY KEY,
    corrida_id          BIGINT NOT NULL,
    codigo_pais         VARCHAR(10) NOT NULL,
    codigo_indicador    VARCHAR(50) NOT NULL,
    anio                SMALLINT NOT NULL,
    valor               DECIMAL(24,4) NULL,
    cargado_en          DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    INDEX idx_stg_corrida (corrida_id)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS indicadores (
    codigo_pais         CHAR(3) NOT NULL,
    codigo_indicador    VARCHAR(50) NOT NULL,
    anio                SMALLINT NOT NULL,
    valor               DECIMAL(24,4) NULL,
    actualizado_en      DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (codigo_pais, codigo_indicador, anio),
    INDEX idx_indicador_anio (codigo_indicador, anio),
    CONSTRAINT fk_indicadores_pais FOREIGN KEY (codigo_pais)
        REFERENCES paises (codigo_iso3)
) ENGINE=InnoDB;
