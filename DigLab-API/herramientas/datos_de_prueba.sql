-- Datos de prueba de la base LOCAL (diglab_local), para probar la API sin la base de la escuela.
-- Todo es inventado. Lo corre herramientas\base_local.ps1 después de db/01_schema.sql,
-- db/02_seed.sql (con su nombre cambiado) y las migraciones de la 03 a la 31.
--
-- El administrador con contraseña PBKDF2, la versión publicada (con sus trozos) y su orden
-- de «actualizar ya» no están aquí: los agrega base_local.ps1, porque hay que calcularlos.
--
-- Un caso por laboratorio del seed:
--   1 Laboratorio de Computo 1: kiosco puesto, reiniciar al terminar, con una clase AHORA.
--   2 Laboratorio de Computo 2: sin kiosco (la administración lo quitó).
--   3 Laboratorio de Computo 3: sin códigos (uso libre), suspender al terminar.
--   4 Laboratorio de Redes:     deshabilitado.

USE diglab_local;

INSERT INTO laboratorios_kiosco (laboratorios_idlaboratorios, sin_kiosco, cambiado_en, al_terminar) VALUES
    (1, 0, NOW(), 'reiniciar'),
    (2, 1, NOW(), 'reiniciar'),
    (3, 0, NOW(), 'suspender')
ON DUPLICATE KEY UPDATE sin_kiosco = VALUES(sin_kiosco), al_terminar = VALUES(al_terminar), cambiado_en = NOW();

UPDATE laboratorios SET modo_codigo = 'sin_codigo' WHERE idlaboratorios = 3;
UPDATE laboratorios SET activo = 0 WHERE idlaboratorios = 4;

-- Una clase que se está dando ahora en el laboratorio 1 (la clase 1 del seed): de la hora en punto
-- a dos horas después. Si la base se arma a otra hora, base_local.ps1 -Rehacer la vuelve a poner.
INSERT INTO horarios (clases_idclases, laboratorios_idlaboratorios, dia_semana, hora_inicio, hora_fin)
VALUES (1, 1, WEEKDAY(CURDATE()) + 1,
        SEC_TO_TIME(FLOOR(TIME_TO_SEC(CURTIME()) / 3600) * 3600),
        SEC_TO_TIME(LEAST(FLOOR(TIME_TO_SEC(CURTIME()) / 3600) * 3600 + 7200, 86340)));

-- Una cancelación mañana y una sesión extra pasado mañana en el laboratorio 1 (para la copia local).
INSERT INTO horario_excepciones (tipo, fecha, horarios_idhorarios, laboratorios_idlaboratorios, motivo, creada_en)
SELECT 'cancelada', CURDATE() + INTERVAL 1 DAY, h.idhorarios, NULL, 'Prueba: día inhábil', NOW()
FROM horarios h WHERE h.laboratorios_idlaboratorios = 1 ORDER BY h.idhorarios LIMIT 1;

INSERT INTO horario_excepciones (tipo, fecha, clases_idclases, laboratorios_idlaboratorios, hora_inicio, hora_fin, motivo, creada_en)
VALUES ('extra', CURDATE() + INTERVAL 2 DAY, 1, 1, '16:00:00', '18:00:00', 'Prueba: recuperación', NOW());

-- Ajustes públicos: SIIA encendido y un aviso de privacidad partido en dos (clave#2), para ver que se une.
INSERT INTO configuracion (clave, valor) VALUES
    ('siia_docentes', '1'),
    ('siia_estudiantes', '0'),
    ('aviso_privacidad_texto', 'Aviso de privacidad de prueba, primera parte. '),
    ('aviso_privacidad_texto#2', 'Segunda parte del aviso de prueba.'),
    ('aviso_privacidad_url', 'https://ejemplo.invalid/aviso')
ON DUPLICATE KEY UPDATE valor = VALUES(valor);

-- Como en la escuela (db/31, DigLab 1.4.2): los laboratorios en un grupo con su administrador
-- (ADMIN001 entra a su grupo, no como master) y el master en la lista de masters (base_local.ps1
-- pone ahi a ADMINPRUEBA, que se crea despues). El laboratorio 4 se queda sin grupo: lo usa
-- probar_etapa1_local.ps1 para una suspension que solo vale en un grupo.
INSERT INTO grupos_laboratorios (nombre, creado_en) VALUES ('Sistemas Computacionales', NOW());
SET @grupo = LAST_INSERT_ID();
INSERT INTO laboratorios_grupo (laboratorios_idlaboratorios, grupos_idgrupos) VALUES (1, @grupo), (2, @grupo), (3, @grupo);
INSERT INTO usuarios_grupo (usuarios_idusuarios, grupos_idgrupos)
SELECT idusuarios, @grupo FROM usuarios WHERE numero_identificador = 'ADMIN001';

-- Una memoria de emergencia inventada (la huella no es de ninguna memoria real).
INSERT INTO memorias_emergencia (nombre, modelo, huella, agregada_en)
VALUES ('Memoria de prueba', 'USB inventada',
        'pbkdf2-sha256$100000$AAAAAAAAAAAAAAAAAAAAAA==$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=', NOW());
