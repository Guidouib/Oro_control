// Con OROCONTROL_PRUEBAS_SQLSERVER todas las pruebas comparten una base: no pueden correr en paralelo.
// Con SQLite en memoria cada prueba tiene su base, y el costo de correrlas en serie es de un par de segundos.
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]
