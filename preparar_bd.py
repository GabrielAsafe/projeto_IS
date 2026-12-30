"""Executar na raiz do projeto SOLID, com o middleware e as simulações parados."""
import argparse
import os
from pathlib import Path
import shutil
import sqlite3
import tempfile
from contextlib import closing

def validar(db):
    if db.execute("PRAGMA integrity_check").fetchall() != [('ok',)] or db.execute("PRAGMA foreign_key_check").fetchall():
        raise ValueError("Falha na integridade SQLite ou nas chaves estrangeiras.")

def verificar_amostra(db):
    validar(db)
    if not db.execute("""SELECT 1 FROM Applications a JOIN Channels c ON a.Id=c.AppID
      JOIN DataRecords d ON c.Id=d.ChannelID JOIN Subscriptions s ON s.ChannelID=c.Id
      WHERE a.ResourceName='app1' AND c.ResourceName='channel1'
      AND d.ResourceName='dr1' AND s.ResourceName='sub1'
      AND a.ResType='application' AND c.ResType='channel' AND d.ResType='data-record'
      AND s.ResType='subscription' AND s.EVT IN (1,2)""").fetchone():
        raise ValueError("Os quatro recursos obrigatórios estão ausentes ou mal relacionados.")
    for table in ('Applications','Channels','DataRecords','Subscriptions'):
        print(table,db.execute(f'SELECT COUNT(*) FROM {table}').fetchone()[0])

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--aplicar', action='store_true',help='Criar cópia de segurança e instalar a amostra validada')
    args=parser.parse_args()
    root=Path.cwd()
    data=root/'Data'
    target=data/'database.db'
    if not (root/'SOLID.slnx').is_file() or data.is_symlink() or target.is_symlink():
        raise ValueError("Confirma a raiz do projeto e os caminhos de Data e database.db.")
    def verificar_parado():
        for suffix in ('-wal','-shm','-journal'):
            if Path(str(target)+suffix).exists():
                raise ValueError("Ficheiros auxiliares SQLite presentes. Fecha os serviços e o editor SQLite. Não apagues ficheiros auxiliares manualmente.")
    with tempfile.TemporaryDirectory(dir=data) as temp:
        candidate=Path(temp)/'database.db'
        with closing(sqlite3.connect(candidate)) as new:
            for name in ('schema.sql','seed.sql'):
                new.executescript((data/name).read_text(encoding='utf-8-sig'))
            new.commit()
            verificar_amostra(new)
        if not args.aplicar:
            print("Amostra verificada. BD atual inalterada. Usa --aplicar para instalar.")
            return
        verificar_parado()
        if target.exists():
            backup=Path(tempfile.mkdtemp(prefix='SOLID-backup-',dir=root.parent))
            print("Cópia de segurança:",backup)
            for name in ('schema.sql','seed.sql'):
                shutil.copy2(data/name,backup/name)
            with closing(sqlite3.connect(target.as_uri()+'?mode=ro',uri=True)) as old, closing(sqlite3.connect(backup/'database.db')) as saved:
                old.backup(saved)
                validar(saved)
                print("Data-records preservados:",saved.execute('SELECT COUNT(*) FROM DataRecords').fetchone()[0])
        verificar_parado()
        os.replace(candidate,target)
        print("BD instalada:",target)
if __name__=='__main__':
    try:
        main()
    except (OSError,ValueError,sqlite3.Error) as err:
        raise SystemExit(f'Operação interrompida. {err}')
