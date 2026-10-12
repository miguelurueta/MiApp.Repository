# Pruebas MySQL de edición de expedientes

Estas pruebas son propietarias de `MiApp.Repository` y usan Testcontainers; nunca se conectan a bases de tenant ni a QA compartida.

## Infraestructura

- Imagen automatizada: `mysql:5.7`.
- Motor objetivo del producto: MySQL 5.1.
- La imagen 5.7 se usa como infraestructura desechable disponible para comprobar Dapper, bloqueo InnoDB, transacción y semántica SQL compatible. La compatibilidad exacta con 5.1 sigue siendo un riesgo explícito y no se declara demostrada por una ejecución 5.7.
- Tablas de prueba: `expediente_archivo` y `ra_log_expediente`, creadas con `ENGINE=InnoDB` dentro del contenedor efímero.
- Precisión de `fecha_registro`: `DATETIME` a segundos, sin fracciones, igual al contrato legacy protegido.

## Aislamiento y limpieza

- Cada prueba obtiene un contenedor nuevo mediante el ciclo de vida de xUnit.
- El esquema se recrea con `DROP TABLE IF EXISTS`, `CREATE TABLE` y un único seed determinista.
- Al terminar se elimina el contenedor completo; no quedan datos persistentes.
- La prueba concurrente usa dos conexiones físicas y el mismo token `fecha_registro`.
- La prueba de rollback elimina la tabla de log para provocar un fallo posterior al `UPDATE` y comprueba que la fila conserva nombre y versión originales.

## Ejecución

```powershell
dotnet test tests/MiApp.Repository.Tests/MiApp.Repository.Tests.csproj
```

Requiere Docker operativo. En la línea base local de 2026-10-11 el proyecto compiló, pero ambas pruebas quedaron bloqueadas antes de iniciar por `Docker is either not running or misconfigured`. Esa limitación no sustituye la ejecución obligatoria en CI autorizado.

