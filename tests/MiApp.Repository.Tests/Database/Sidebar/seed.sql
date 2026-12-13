INSERT INTO empresa_gestion_documental VALUES(2,1);
INSERT INTO gestor_modulos VALUES(1,2,'GESTOR DOCUMENTAL','fixture',1);
INSERT INTO remit_dest_interno (id_Remit_Dest_Int, EMPRESA_GESTION_DOCUMENTAL_ID_EMPRESA, Estado_Usuario, fecha_limite_acceso)
VALUES (10,2,1,NULL),(11,2,1,NULL),(20,2,1,NULL),(30,2,1,NULL),(31,2,1,NULL),(40,2,1,NULL),
       (50,2,1,NULL),(51,2,1,NULL),(52,2,1,'2000-01-01'),(60,2,1,NULL),(70,2,1,NULL);
INSERT INTO usuario_workflow VALUES(71,70,1,NULL);
INSERT INTO usuarios_da VALUES(71,70,1,0,NULL);
INSERT INTO usuario_radicador VALUES(71,70);
