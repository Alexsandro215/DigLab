# Compara la ESTRUCTURA de la base de la escuela (los CREATE TABLE de un respaldo de mysqldump;
# no lee los datos) con la de SQL Server (columnas.csv: tabla,columna,tipo,nulo,largo de INFORMATION_SCHEMA).
# Antes de copiar los datos: dice que tablas y columnas no pasan, los tipos distintos y los textos
# que no cabrian.
#   sqlcmd -S SERVIDOR -E -d teschi_otru -W -s "," -h -1 -Q "SET NOCOUNT ON; SELECT TABLE_NAME, COLUMN_NAME,
#     DATA_TYPE, IS_NULLABLE, COALESCE(CHARACTER_MAXIMUM_LENGTH, 0) FROM INFORMATION_SCHEMA.COLUMNS
#     WHERE TABLE_SCHEMA = 'dbo' ORDER BY TABLE_NAME, ORDINAL_POSITION" > columnas.csv
#   python comparar_esquema.py respaldo_de_mysql.sql columnas.csv
import re, sys, csv
dump, csv_sql = sys.argv[1], sys.argv[2]
texto = open(dump, encoding='utf-8', errors='replace').read()
escuela = {}
for tabla, cuerpo in re.findall(r'CREATE TABLE `(\w+)` \((.*?)\n\) ENGINE', texto, re.S):
    cols = {}
    for l in cuerpo.split('\n'):
        m = re.match(r'\s*`(\w+)` (\w+(?:\([^)]*\))?)(.*)', l)
        if m:
            cols[m.group(1).lower()] = (m.group(2).lower(), 'NOT NULL' not in m.group(3))
    pk = re.search(r'PRIMARY KEY \(([^)]*)\)', cuerpo)
    escuela[tabla.lower()] = (cols, pk.group(1).replace('`', '') if pk else '')
sql = {}
for fila in csv.reader(open(csv_sql, encoding='utf-8-sig')):
    if len(fila) < 4 or fila[0] == 'TABLE_NAME':
        continue
    sql.setdefault(fila[0].lower(), {})[fila[1].lower()] = (fila[2].lower() + ('(%s)' % fila[4] if fila[4] not in ('0', '') else ''), fila[3] == 'YES')

def familia(t):
    t = t.split('(')[0]
    return {'varchar': 'texto', 'nvarchar': 'texto', 'char': 'texto', 'nchar': 'texto', 'text': 'texto', 'mediumtext': 'texto', 'longtext': 'texto',
            'int': 'entero', 'bigint': 'entero', 'smallint': 'entero', 'tinyint': 'entero', 'bit': 'entero',
            'date': 'fecha', 'datetime': 'fechahora', 'datetime2': 'fechahora', 'timestamp': 'fechahora', 'time': 'hora',
            'enum': 'texto', 'decimal': 'decimal', 'mediumblob': 'binario', 'blob': 'binario', 'varbinary': 'binario', 'longblob': 'binario'}.get(t, t)

print('Tablas de la escuela que SQL Server no tiene (no se copian):', ', '.join(sorted(set(escuela) - set(sql))) or '-')
print('Tablas de SQL Server que la escuela no tiene (quedan vacias):', ', '.join(sorted(set(sql) - set(escuela))) or '-')
for t in sorted(set(escuela) & set(sql)):
    ce, pk = escuela[t]
    cs = sql[t]
    faltan = sorted(set(ce) - set(cs))
    sobran = sorted(set(cs) - set(ce))
    tipos = [(c, ce[c][0], cs[c][0]) for c in sorted(set(ce) & set(cs)) if familia(ce[c][0]) != familia(cs[c][0])]
    nulos = [c for c in sorted(set(ce) & set(cs)) if ce[c][1] and not cs[c][1]]
    def largo(t):
        m = re.search(r'\((\d+)\)', t)
        return int(m.group(1)) if m else (10**9 if t.split('(')[0] in ('text', 'mediumtext', 'longtext') or '(-1)' in t else 0)
    cortos = [(c, ce[c][0], cs[c][0]) for c in sorted(set(ce) & set(cs)) if familia(ce[c][0]) == 'texto' and largo(ce[c][0]) > largo(cs[c][0])]
    if cortos:
        print('\n== %s: texto mas largo en la escuela' % t)
        for c, a, b in cortos: print('   %s  escuela %s -> SQL Server %s' % (c, a, b))
    if faltan or sobran or tipos or nulos:
        print('\n== %s (llave primaria en la escuela: %s)' % (t, pk))
        if faltan: print('   solo en la escuela (no se copian):', ', '.join(faltan))
        if sobran: print('   solo en SQL Server (quedan NULL o su valor por defecto):', ', '.join(sobran))
        for c, a, b in tipos: print('   tipo distinto: %s  escuela %s -> SQL Server %s' % (c, a, b))
        if nulos: print('   en la escuela admite NULL y en SQL Server no:', ', '.join(nulos))
