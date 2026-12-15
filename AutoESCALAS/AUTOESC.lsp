;;; ============================================================
;;; AUTOESC.lsp v11 - Actualiza escala numerica y grafica
;;; Rutina LISP desarrollada por INGEMISUR, S.L.
;;; v11: bloque renombrado de ESCALAS a AE_ESCALAS. El nombre
;;;      ESCALAS entraba en conflicto con el bloque homonimo que
;;;      usan otros programas de perfiles para la escala de trazado.
;;; v10: actua SOLO sobre la presentacion actual (filtro DXF 410
;;;      = CTAB). Cada layout conserva su propia escala: copiar el
;;;      bloque de una presentacion a otra ya no provoca que una
;;;      ejecucion cambie el cajetin de todas las presentaciones.
;;; v9: tambien la INSERCION del bloque se fuerza a la capa
;;;     CAJETIN (corrige inserciones hechas con otra capa activa).
;;; v8: los atributos se fuerzan a la capa CAJETIN al actualizar
;;;     (se crea si no existe). Configurable en esc:capa.
;;; v7: el clic localiza el viewport por CONTENCION del punto:
;;;     basta pinchar en cualquier lugar dentro de la ventana,
;;;     sin precision. OSNAP desactivado durante el prompt.
;;; v6: prompt UNIFICADO (initget 128 + getpoint): un clic designa
;;;     el viewport, o se teclea la escala directamente. Sin Enter
;;;     intermedio para cambiar de modo.
;;; v5: filtro (0 . "VIEWPORT") en la designacion: ignora
;;;     polilineas superpuestas y SELECTIONCYCLING.
;;; v4: lectura automatica de escala desde viewport.
;;; Bloque: AE_ESCALAS con atributos ESC_NUM, M1..M6
;;;
;;; Comandos: AUTOESC o AE (los dos son equivalentes)
;;;   - Pincha en cualquier punto DENTRO de la ventana grafica
;;;     para leer su escala,
;;;   - o teclea directamente la escala (ej. 50000) y Enter.
;;;   - Enter en vacio: cancela.
;;;
;;; v3: admite cualquier escala (getreal en vez de getint).
;;; v2: busqueda por nombre efectivo (bloques dinamicos).
;;; ============================================================

;; --------------------------------------------------------------
;; CONFIGURACION
;; --------------------------------------------------------------
;; Unidad del espacio modelo expresada en mm (papel siempre en mm):
;;   modelo en METROS      -> 1000.0   (topografia, lo habitual)
;;   modelo en MILIMETROS  -> 1.0
;;   modelo en CENTIMETROS -> 10.0
(setq esc:factor 1000.0)

;; Nombre del bloque de escala. NO usar "ESCALAS": es el nombre del
;; bloque de escala de perfiles de otros programas y entraria en conflicto.
(setq esc:nomblq "AE_ESCALAS")

;; Capa en la que deben quedar los atributos (numeros) del bloque.
;; Se fuerza en cada actualizacion; si no existe, se crea.
(setq esc:capa "CAJETIN")

;; --------------------------------------------------------------
;; AUXILIARES
;; --------------------------------------------------------------

;; Formatea un numero: entero sin decimales, si no con 2 (coma)
(defun esc:fmt (v)
  (if (< (abs (- v (fix v))) 1e-6)
    (itoa (fix v))
    (vl-string-translate "." "," (rtos v 2 2))
  )
)

;; Separador de miles con punto: 10000 -> "10.000"
(defun esc:miles (n / s len res i)
  (setq s (itoa n) len (strlen s) res "" i 0)
  (while (< i len)
    (setq res (strcat (substr s (- len i) 1) res)
          i   (1+ i))
    (if (and (= (rem i 3) 0) (< i len))
      (setq res (strcat "." res))
    )
  )
  res
)

;; Lee la escala 1:N de una ventana grafica (entidad VIEWPORT).
;; DXF 45 = altura de la vista en unidades de modelo
;; DXF 41 = altura de la ventana en unidades de papel (mm)
;; N = (45/41) * esc:factor, redondeado a entero.
;; Devuelve N (entero) o nil si la entidad no es un viewport.
(defun esc:vpescala (ent / ed)
  (setq ed (entget ent))
  (if (and ed (= (cdr (assoc 0 ed)) "VIEWPORT"))
    (fix (+ 0.5 (* esc:factor
                   (/ (cdr (assoc 45 ed)) (cdr (assoc 41 ed))))))
    nil
  )
)

;; Crea la capa si no existe (color blanco/negro 7, linea continua)
(defun esc:asegcapa (capa)
  (if (not (tblsearch "LAYER" capa))
    (entmake (list '(0 . "LAYER")
                   '(100 . "AcDbSymbolTableRecord")
                   '(100 . "AcDbLayerTableRecord")
                   (cons 2 capa)
                   '(70 . 0)
                   '(62 . 7)
                   '(6 . "Continuous")))
  )
)

;; Devuelve el VIEWPORT de la presentacion actual que CONTIENE el
;; punto pt (coords. de papel), o nil si no hay ninguno.
;; - Descarta el viewport principal de papel (DXF 69 = 1).
;; - Si hay varios anidados/solapados, devuelve el de menor area.
;; - Ventanas recortadas no rectangulares: se usa su rectangulo
;;   envolvente (centro 10, ancho 40, alto 41).
(defun esc:vpen (pt / ss n ename ed cx cy w h a best besta x y)
  (setq ss (ssget "_X"
             (list '(0 . "VIEWPORT") (cons 410 (getvar "CTAB")))))
  (setq x (car pt) y (cadr pt) best nil besta nil n 0)
  (if ss
    (repeat (sslength ss)
      (setq ename (ssname ss n)
            ed    (entget ename))
      (if (/= (cdr (assoc 69 ed)) 1)     ; no es el vp. de papel
        (progn
          (setq cx (car  (cdr (assoc 10 ed)))
                cy (cadr (cdr (assoc 10 ed)))
                w  (cdr (assoc 40 ed))
                h  (cdr (assoc 41 ed)))
          (if (and (<= (abs (- x cx)) (+ (/ w 2.0) 0.1))
                   (<= (abs (- y cy)) (+ (/ h 2.0) 0.1)))
            (progn
              (setq a (* w h))
              (if (or (null besta) (< a besta))
                (setq best ename besta a)
              )
            )
          )
        )
      )
      (setq n (1+ n))
    )
  )
  best
)

;; --------------------------------------------------------------
;; COMANDO PRINCIPAL
;; --------------------------------------------------------------
(defun c:AUTOESC (/ e r in vp osm fin m2 m3 vals ss n ename obj ed ent
                 tag par cnt sinatt efn)
  (vl-load-com)
  (setq e nil)

  ;; ---------- ENTRADA: clic en viewport O teclear la escala ----------
  ;; initget 128 (entrada arbitraria) + getpoint: el mismo prompt
  ;; acepta un CLIC (devuelve punto) o TECLEAR el numero (devuelve
  ;; cadena). Sin cambio de modo.
  ;; El clic puede caer en CUALQUIER punto INTERIOR del viewport
  ;; (o su borde): se localiza por contencion del punto, no por
  ;; designacion, asi que no requiere precision, ignora polilineas
  ;; superpuestas y no interfiere con SELECTIONCYCLING.
  ;; El OSNAP se desactiva solo durante este prompt.
  (setq osm (getvar "OSMODE"))
  (setvar "OSMODE" 0)
  (while (and (null e) (/= fin T))
    (initget 128)
    (setq in (getpoint
      "\nPincha dentro de la ventana grafica o teclea la escala 1: "))
    (cond
      ;; --- Clic: localizar el viewport que contiene el punto ---
      ((listp in)
       (setq vp (esc:vpen in))
       (if vp
         (progn
           (setq e (esc:vpescala vp))
           (if e
             (princ (strcat "\nEscala leida del viewport: 1:"
                            (esc:miles e)))
           )
         )
         (princ "\n** Ese punto no cae dentro de ninguna ventana grafica. Repite, o teclea la escala.")
       )
      )
      ;; --- Cadena tecleada: interpretarla como numero ---
      ((= (type in) 'STR)
       (setq r (distof in 2))
       (if (and r (> r 0.0))
         (setq e (fix (+ r 0.5)))
         (princ "\n** Escala no valida. Repite.")
       )
      )
      ;; --- Enter en vacio: cancelar ---
      (T (setq fin T))
    )
  )
  (setvar "OSMODE" osm)

  ;; ---------- PROCESO ----------
  (if (and e (> e 0))
    (progn
      (setq m2   (/ e 200.0)
            m3   (/ e 100.0)
            vals (list
                   (cons "ESC_NUM" (strcat "1:" (esc:miles e)))
                   (cons "M1" "0")
                   (cons "M2" (esc:fmt m2))
                   (cons "M3" (esc:fmt m3))
                   (cons "M4" (esc:fmt (+ m3 m2)))
                   (cons "M5" (esc:fmt (+ m3 (* 2 m2))))
                   (cons "M6" (strcat (esc:fmt (+ m3 (* 3 m2))) "m"))
                 )
            cnt    0
            sinatt 0
      )
      ;; Garantiza que la capa de destino existe
      (esc:asegcapa esc:capa)
      ;; Solo las inserciones de la PRESENTACION ACTUAL (DXF 410 =
      ;; CTAB): cada layout conserva su propia escala. El nombre se
      ;; comprueba por nombre EFECTIVO (compatible con bloques
      ;; dinamicos)
      (setq ss (ssget "_X"
                 (list '(0 . "INSERT") (cons 410 (getvar "CTAB")))))
      (if ss
        (progn
          (setq n 0)
          (repeat (sslength ss)
            (setq ename (ssname ss n)
                  obj   (vlax-ename->vla-object ename)
                  efn   (strcase
                          (if (vlax-property-available-p obj 'EffectiveName)
                            (vla-get-effectivename obj)
                            (vla-get-name obj)))
            )
            (if (= efn (strcase esc:nomblq))
              (progn
                ;; fuerza la capa de la INSERCION del bloque (DXF 8):
                ;; corrige bloques insertados con otra capa activa
                (setq ed (entget ename))
                (if (/= (strcase (cdr (assoc 8 ed))) (strcase esc:capa))
                  (progn
                    (entmod (subst (cons 8 esc:capa) (assoc 8 ed) ed))
                    (entupd ename)
                  )
                )
                (if (= 1 (cdr (assoc 66 (entget ename))))
                  (progn
                    (setq ent (entnext ename))
                    (while (and ent
                                (= (cdr (assoc 0 (setq ed (entget ent))))
                                   "ATTRIB"))
                      (setq tag (strcase (cdr (assoc 2 ed))))
                      (if (setq par (assoc tag vals))
                        (progn
                          ;; actualiza el valor del atributo
                          (setq ed (subst (cons 1 (cdr par)) (assoc 1 ed) ed))
                          ;; fuerza la capa de destino (DXF 8)
                          (setq ed (subst (cons 8 esc:capa) (assoc 8 ed) ed))
                          (entmod ed)
                          (entupd ent)
                        )
                      )
                      (setq ent (entnext ent))
                    )
                    (setq cnt (1+ cnt))
                  )
                  (setq sinatt (1+ sinatt))
                )
              )
            )
            (setq n (1+ n))
          )
        )
      )
      ;; ---------- RESULTADO ----------
      (cond
        ((> cnt 0)
         (princ (strcat "\n>> Escala actualizada a 1:" (esc:miles e)
                        " en " (itoa cnt)
                        " insercion(es) de esta presentacion."))
         (if (> sinatt 0)
           (princ (strcat "\n** Aviso: " (itoa sinatt)
                          " insercion(es) de \"" esc:nomblq
                          "\" SIN atributos (no actualizadas)."))
         )
        )
        ((> sinatt 0)
         (princ (strcat "\n** El bloque \"" esc:nomblq "\" existe ("
                        (itoa sinatt)
                        " insercion(es)) pero NO tiene atributos."
                        "\n** Revisa que los textos sean ATTDEF y "
                        "redefine el bloque (BEDIT + ATTSYNC)."))
        )
        (T
         (princ (strcat "\n** No se encontro ninguna insercion del bloque \""
                        esc:nomblq "\" en la presentacion actual ("
                        (getvar "CTAB") ")."))
        )
      )
    )
    (princ "\n** Operacion cancelada o escala no valida.")
  )
  (princ)
)

;; --------------------------------------------------------------
;; ALIAS DEL COMANDO
;; Los tres nombres ejecutan la misma rutina:
;;   AUTOESC    - nombre original
;;   AE      - atajo rapido (2 teclas)
;; --------------------------------------------------------------
(defun c:AE      () (c:AUTOESC))

(princ "\nAUTOESC.lsp v11 cargado (bloque AE_ESCALAS). Comandos: AUTOESC o AE -> pincha dentro del viewport o teclea la escala (solo presentacion actual).")
(princ)
