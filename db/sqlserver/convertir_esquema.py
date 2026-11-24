# Traduce el esquema de DigLab en MySQL (SHOW CREATE TABLE de las 37 tablas) a T-SQL de SQL Server 2019.
# Uso: python convertir_esquema.py esquema_mysql.sql salida.sql [respaldo_de_la_escuela.sql]
#  - esquema_mysql.sql: SHOW CREATE TABLE de cada tabla de una base con todas las migraciones (db/01 a db/31).
#  - El respaldo de la escuela (opcional; solo se leen sus CREATE TABLE): un texto mas largo alla se
#    respeta aqui, para que la copia de los datos quepa.
#  - Tipos: int/bigint/smallint igual; tinyint -> TINYINT; varchar -> NVARCHAR; char -> NCHAR; text -> NVARCHAR(MAX);
#    mediumblob -> VARBINARY(MAX); datetime -> DATETIME2(0); time -> TIME(0); date -> DATE; enum -> NVARCHAR + CHECK.
#  - AUTO_INCREMENT -> IDENTITY(1,1).
#  - UNIQUE con columnas que admiten NULL -> indice unico FILTRADO (MySQL deja repetir NULL; SQL Server no).
#  - Llaves foraneas al final, sin ON UPDATE (los ids no cambian), y con el ON DELETE de MySQL; las que SQL Server
#    rechace por "multiple cascade paths" se resuelven a mano en la lista CASCADA_QUITADA.
import re, sys

entrada, salida = sys.argv[1], sys.argv[2]
texto = open(entrada, encoding='utf-8').read()
tablas = re.findall(r'CREATE TABLE `(\w+)` \((.*?)\n\) ENGINE', texto, re.S)
# Opcional: la estructura de la base de la escuela (los CREATE TABLE de un respaldo; no se leen
# los datos). Un texto mas largo alla se respeta aqui, para que la copia de los datos quepa.
largos_escuela = {}
if len(sys.argv) > 3:
    otro = open(sys.argv[3], encoding='utf-8', errors='replace').read()
    for t_, cuerpo_ in re.findall(r'CREATE TABLE `(\w+)` \((.*?)\n\) ENGINE', otro, re.S):
        for c_, n_ in re.findall(r'`(\w+)` (?:var)?char\((\d+)\)', cuerpo_):
            largos_escuela[(t_.lower(), c_.lower())] = int(n_)

# FK cuyo ON DELETE se cambia a NO ACTION porque SQL Server no admite dos caminos de cascada a la misma tabla.
# El codigo que borra esas filas padre lo hace a mano (ver db/sqlserver/LEEME.md).
CASCADA_QUITADA = {
    # Dos llaves de ciclo_cargas a clases: SQL Server solo deja una con accion. Queda clase_origen (SET NULL);
    # clase_publicada la suelta DigLab antes de borrar clases.
    'fk_ciclo_cargas_publicada',
    # clases -> horarios -> horario_excepciones ya borra las cancelaciones; las extras de una clase las borra
    # DigLab antes de borrar la clase.
    'fk_excepciones_clase',
    # horarios -> codigos_accesos (SET NULL) ya existe; el enlace a una extra lo suelta DigLab antes de borrarla.
    'fk_codigos_excepcion',
    # Un laboratorio solo se borra si no tiene horario, sesiones ni excepciones (LaboratoriosDatos.Borrar).
    'fk_excepciones_laboratorio', 'fk_horarios_laboratorio', 'fk_codigos_laboratorio',
}
# Tablas que DigLab nunca borra (se dan de baja o se anonimizan): sus llaves no necesitan accion.
NUNCA_SE_BORRAN = {'usuarios', 'grupos', 'materias', 'carreras', 'semestres', 'codigos_accesos', 'registros_bitacoras'}

def tipo(t, columna, tabla):
    t = t.strip()
    m = re.match(r"enum\((.*)\)", t, re.I)
    if m:
        valores = re.findall(r"'([^']*)'", m.group(1))
        largo = max(len(v) for v in valores)
        return 'NVARCHAR(%d)' % max(largo, 1), valores
    m = re.match(r'(\w+)(\((\d+)(,(\d+))?\))?', t)
    base, n = m.group(1).lower(), m.group(3)
    mapa = {'int': 'INT', 'bigint': 'BIGINT', 'smallint': 'SMALLINT', 'tinyint': 'TINYINT',
            'date': 'DATE', 'datetime': 'DATETIME2(0)', 'time': 'TIME(0)', 'text': 'NVARCHAR(MAX)',
            'mediumtext': 'NVARCHAR(MAX)', 'longtext': 'NVARCHAR(MAX)', 'blob': 'VARBINARY(MAX)',
            'mediumblob': 'VARBINARY(MAX)', 'longblob': 'VARBINARY(MAX)'}
    if base == 'varchar':
        return 'NVARCHAR(%d)' % max(int(n), largos_escuela.get((tabla.lower(), columna.lower()), 0)), None
    if base == 'char':
        return 'NCHAR(%s)' % n, None
    if base == 'decimal':
        return 'DECIMAL(%s,%s)' % (n, m.group(5) or '0'), None
    if base in mapa:
        return mapa[base], None
    raise ValueError('Tipo sin traducir: %s en %s.%s' % (t, tabla, columna))

def nombre(n):
    return '[' + n + ']'

def cols(lista):
    return ', '.join(nombre(c) for c in re.findall(r'`(\w+)`', lista))

out = []
out.append('-- =============================================================================')
out.append('-- DigLab: esquema completo para SQL Server 2019 (lo que dejan las migraciones db/01 a db/31 en MySQL).')
out.append('-- Generado con convertir_esquema.py; ver db/sqlserver/LEEME.md. Repetible: no hace nada si la tabla ya existe.')
out.append('-- =============================================================================')
out.append('SET NOCOUNT ON;')
out.append('-- Los indices filtrados (unicos con NULL) los exigen; DigLab (SqlClient) ya los trae encendidos.')
out.append('SET QUOTED_IDENTIFIER ON;')
out.append('SET ANSI_NULLS ON;')
out.append('')
fks = []
indices = []
for tabla, cuerpo in tablas:
    lineas = [l.strip().rstrip(',') for l in cuerpo.strip().split('\n')]
    columnas, nulas, pk = [], set(), None
    checks = []
    for l in lineas:
        if l.startswith('`'):
            m = re.match(r'`(\w+)` (.+)', l)
            col, resto = m.group(1), m.group(2)
            m2 = re.match(r"(enum\(.*?\)|\w+(\([\d,]+\))?)(.*)", resto, re.I)
            tsql, valores = tipo(m2.group(1), col, tabla)
            mods = m2.group(3)
            nulo = 'NOT NULL' if 'NOT NULL' in mods else 'NULL'
            if nulo == 'NULL':
                nulas.add(col)
            ident = ' IDENTITY(1,1)' if 'AUTO_INCREMENT' in mods else ''
            dflt = ''
            md = re.search(r"DEFAULT ('([^']*)'|NULL|\d+)", mods)
            if md and md.group(1) != 'NULL':
                v = md.group(2) if md.group(2) is not None else md.group(1)
                es_num = tsql in ('INT', 'BIGINT', 'SMALLINT', 'TINYINT') or tsql.startswith('DECIMAL')
                dflt = ' CONSTRAINT [DF_%s_%s] DEFAULT %s' % (tabla, col, v if es_num else "N'" + v.replace("'", "''") + "'")
            columnas.append('    %s %s%s %s%s' % (nombre(col), tsql, ident, nulo, dflt))
            if valores:
                checks.append('    CONSTRAINT [CK_%s_%s] CHECK (%s IN (%s))' % (tabla, col, nombre(col), ', '.join("N'%s'" % v for v in valores)))
        elif l.startswith('PRIMARY KEY'):
            pk = '    CONSTRAINT [PK_%s] PRIMARY KEY (%s)' % (tabla, cols(l))
        elif l.startswith('UNIQUE KEY'):
            m = re.match(r'UNIQUE KEY `(\w+)` \((.*)\)', l)
            nom, lista = m.group(1), re.findall(r'`(\w+)`', m.group(2))
            filtro = [c for c in lista if c in nulas]
            donde = (' WHERE ' + ' AND '.join('%s IS NOT NULL' % nombre(c) for c in filtro)) if filtro else ''
            indices.append('CREATE UNIQUE INDEX [%s] ON %s (%s)%s;' % (nom, nombre(tabla), ', '.join(nombre(c) for c in lista), donde))
        elif l.startswith('KEY'):
            m = re.match(r'KEY `(\w+)` \((.*)\)', l)
            indices.append('CREATE INDEX [%s] ON %s (%s);' % (m.group(1), nombre(tabla), cols(m.group(2))))
        elif l.startswith('CONSTRAINT') and 'FOREIGN KEY' in l:
            m = re.match(r'CONSTRAINT `(\w+)` FOREIGN KEY \((.*?)\) REFERENCES `(\w+)` \((.*?)\)(.*)', l)
            nom, local, padre, remoto, reglas = m.groups()
            borrar = re.search(r'ON DELETE (CASCADE|SET NULL|RESTRICT|NO ACTION)', reglas)
            accion = borrar.group(1) if borrar else 'NO ACTION'
            if accion == 'RESTRICT':
                accion = 'NO ACTION'
            if nom in CASCADA_QUITADA or padre in NUNCA_SE_BORRAN:
                accion = 'NO ACTION'
            fks.append((nom, tabla, cols(local), padre, cols(remoto), accion))
        elif l.startswith('CONSTRAINT') and 'CHECK' in l:
            m = re.match(r'CONSTRAINT `(\w+)` CHECK \((.*)\)$', l)
            cond = m.group(2).replace('`', '')
            cond = re.sub(r'\b(\w+) between (\S+) and (\S+)', r'\1 BETWEEN \2 AND \3', cond)
            checks.append('    CONSTRAINT [%s] CHECK %s' % (m.group(1), '(' + cond.strip('()') + ')'))
        else:
            raise ValueError('Linea sin traducir en %s: %s' % (tabla, l))
    partes = columnas + ([pk] if pk else []) + checks
    out.append("IF OBJECT_ID(N'dbo.%s', N'U') IS NULL" % tabla)
    out.append('CREATE TABLE dbo.%s (' % nombre(tabla))
    out.append(',\n'.join(partes))
    out.append(');')
    out.append('')

out.append('-- Indices (los unicos con columnas que admiten NULL van filtrados, como se comportan en MySQL).')
for i in indices:
    m = re.match(r'CREATE (UNIQUE )?INDEX \[(\w+)\] ON \[(\w+)\]', i)
    out.append("IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'%s' AND object_id = OBJECT_ID(N'dbo.%s'))" % (m.group(2), m.group(3)))
    out.append('    ' + i)
out.append('')
out.append('-- Llaves foraneas: sin ON UPDATE (los ids son IDENTITY y no cambian).')
for nom, tabla, local, padre, remoto, accion in fks:
    out.append("IF OBJECT_ID(N'dbo.%s', N'F') IS NULL" % nom)
    regla = '' if accion == 'NO ACTION' else ' ON DELETE ' + accion
    out.append('    ALTER TABLE dbo.[%s] ADD CONSTRAINT [%s] FOREIGN KEY (%s) REFERENCES dbo.[%s] (%s)%s;' % (tabla, nom, local, padre, remoto, regla))
out.append('')
open(salida, 'w', encoding='utf-8-sig', newline='\r\n').write('\n'.join(out) + '\n')
print('tablas %d, indices %d, llaves foraneas %d (sin cascada a mano: %d)' % (len(tablas), len(indices), len(fks), len(CASCADA_QUITADA)))
