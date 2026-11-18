;;; ================================================================
;;;  RETICULA.lsp  -  Reticula de coordenadas en Paper Space
;;;
;;;  Archivo UNICO: las versiones se documentan en este encabezado.
;;;  Para actualizar, basta reemplazar este archivo y recargarlo.
;;;
;;;  HISTORIAL DE VERSIONES
;;;  v6: - Nombre de archivo sin version (RETICULA.lsp unico).
;;;      - Seleccion del viewport como AUTOESC: basta hacer CLIC EN EL
;;;        INTERIOR de la ventana grafica (localizacion por contencion
;;;        del punto, sin designar el borde). OSNAP desactivado durante
;;;        el prompt. Ignora polilineas superpuestas y SELECTIONCYCLING.
;;;      - Etiquetas de eje: SIEMPRE se etiqueta la diagonal (inferior
;;;        izquierda + superior derecha), sin logica de prioridad de
;;;        posicion: su ubicacion es fija.
;;;      - Las etiquetas identifican el eje segun el giro de la vista:
;;;        a 0 grados, borde superior "X ETRS89" y borde izquierdo
;;;        "Y ETRS89"; a 90 grados, al reves; otros angulos, segun el
;;;        eje cuyas lineas quedan verticales/horizontales en papel.
;;;      - Politica anti-solape conservada: al ser fija la posicion de
;;;        la etiqueta de eje, es la etiqueta de COORDENADA cercana a
;;;        la esquina la que se omite si invadiria su caja (se mantiene
;;;        la marca, igual que el limite de texto de v4).
;;;  v5: - Etiquetas "(ETRS89)" en los margenes con anti-solape.
;;;      - Separacion horizontal y vertical propia por etiqueta.
;;;      - Opcion de bordes a marcar [Ambos/Horizontal/Vertical].
;;;      - Seleccion con un clic sin Enter (ssget "_+.:E:S").
;;;      - Capa renombrada a MARCO COORDENADAS.
;;;  v4: - Limite de texto: la etiqueta de coordenada se omite si se
;;;        sale de la ventana; la marca se mantiene.
;;;      - Limite de cruces: solo se dibujan si caben enteras.
;;;  v3: - Bloqueo automatico de la capa al terminar el trazado;
;;;        BORRARETICULA desbloquea antes de borrar.
;;;      - Marcas del marco inclinadas paralelas a la cuadricula.
;;;  v2: - Soporte de rotacion de viewport (MVSETUP twist). El giro se
;;;        deduce de las esquinas reales del viewport con TRANS, sin
;;;        depender de DXF 51.
;;;  v1: - Version base: ticks y etiquetas en 4 bordes, cruces
;;;        interiores, separador de miles, seleccion de paso.
;;;
;;;  Comandos:
;;;    RETICULA      -> dibuja la reticula y bloquea la capa
;;;    BORRARETICULA -> desbloquea la capa y elimina sus objetos
;;;
;;;  Uso: APPLOAD -> RETICULA.lsp
;;;       Ir a un Layout (paper space) y ejecutar RETICULA
;;; ================================================================


;;; ----------------------------------------------------------------
;;;  RETICULA-ceil  :  minimo multiplo de S >= V
;;; ----------------------------------------------------------------
(defun RETICULA-ceil (v s / q fr)
  (setq q  (/ v (float s))
        fr (- q (fix q)))
  (if (< (abs fr) 1.0e-9) (setq fr 0.0))
  (* (float s) (if (> fr 0.0) (1+ (fix q)) (fix q)))
)


;;; ----------------------------------------------------------------
;;;  RETICULA-fmt  :  entero con separador de miles "."
;;;  Ejemplo:  500000 -> "500.000"   1000000 -> "1.000.000"
;;; ----------------------------------------------------------------
(defun RETICULA-fmt (n / neg str len result i)
  (setq neg (< n 0)
        n   (fix (abs n))
        str (itoa n)
        len (strlen str)
        result ""
        i   0)
  (while (< i len)
    (if (and (> i 0) (= (rem i 3) 0))
      (setq result (strcat "." result))
    )
    (setq result (strcat (substr str (- len i) 1) result))
    (setq i (1+ i))
  )
  (if neg (strcat "-" result) result)
)


;;; ----------------------------------------------------------------
;;;  RETICULA-twidth  :  anchura aproximada de una cadena de texto
;;;    str - cadena
;;;    h   - altura de texto
;;;  Usa (textbox) para medir con la fuente real; si falla (p. ej. el
;;;  estilo no existe) estima por numero de caracteres.
;;; ----------------------------------------------------------------
(defun RETICULA-twidth (str h / bb)
  (setq bb (vl-catch-all-apply 'textbox
             (list (list (cons 1 str) (cons 40 h) (cons 7 "ARIAL")))))
  (if (and (not (vl-catch-all-error-p bb)) (listp bb) (cadr bb))
    (- (car (cadr bb)) (car (car bb)))     ; xmax - xmin
    (* (strlen str) h 0.62)                ; respaldo estimado
  )
)


;;; ----------------------------------------------------------------
;;;  RETICULA-box  :  caja envolvente (x1 y1 x2 y2) de un texto
;;;    px,py - punto de insercion/alineacion
;;;    w,h   - anchura y altura del texto
;;;    jh    - 0=Izq 1=Cen 2=Der ;  jv - 2=Medio ;  resto=base/inferior
;;; ----------------------------------------------------------------
(defun RETICULA-box (px py w h jh jv / x1 x2 y1 y2)
  (cond ((= jh 0) (setq x1 px               x2 (+ px w)))
        ((= jh 1) (setq x1 (- px (* 0.5 w)) x2 (+ px (* 0.5 w))))
        (T        (setq x1 (- px w)         x2 px)))
  (cond ((= jv 2) (setq y1 (- py (* 0.5 h)) y2 (+ py (* 0.5 h))))
        (T        (setq y1 py               y2 (+ py h))))
  (list x1 y1 x2 y2)
)


;;; ----------------------------------------------------------------
;;;  RETICULA-bovl  :  T si dos cajas (x1 y1 x2 y2) se solapan,
;;;                    ampliadas una holgura g por cada lado.
;;; ----------------------------------------------------------------
(defun RETICULA-bovl (a b g)
  (and (< (- (car a) g)    (caddr b))
       (> (+ (caddr a) g)  (car b))
       (< (- (cadr a) g)   (cadddr b))
       (> (+ (cadddr a) g) (cadr b)))
)


;;; ----------------------------------------------------------------
;;;  RETICULA-txt  :  crea entidad TEXT justificada
;;;    pt  - punto de insercion/alineacion  (lista x y z)
;;;    h   - altura de texto
;;;    str - cadena de texto
;;;    jh  - justif. horizontal  0=Izq  1=Cen  2=Der
;;;    jv  - justif. vertical    0=Baseline  1=Inferior  2=Medio
;;;    lay - nombre de capa
;;; ----------------------------------------------------------------
(defun RETICULA-txt (pt h str jh jv lay)
  (entmake (list
    '(0   . "TEXT")
    (cons 8   lay)
    '(7   . "ARIAL")
    (cons 10  pt)
    (cons 40  h)
    (cons 1   str)
    (cons 72  jh)
    (cons 73  jv)
    (cons 11  pt)
  ))
)


;;; ----------------------------------------------------------------
;;;  RETICULA-tick  :  crea una linea (tick) en papel
;;;    p1, p2 - extremos en coordenadas de papel
;;;    lay    - capa
;;; ----------------------------------------------------------------
(defun RETICULA-tick (p1 p2 lay)
  (entmake (list
    '(0  . "LINE")
    (cons 8  lay)
    (cons 10 p1)
    (cons 11 p2)
  ))
)


;;; ----------------------------------------------------------------
;;;  RETICULA-mark  :  crea una marca (rayita) sobre un borde,
;;;                    inclinada segun la direccion de la linea de
;;;                    cuadricula que la genera (en lugar de ortogonal
;;;                    al marco), para que acompane a las cruces.
;;;    cx,cy   - punto de cruce de la linea con el borde (papel)
;;;    dx,dy   - direccion (unitaria) de la linea de cuadricula
;;;    nox,noy - normal del borde hacia FUERA del viewport
;;;    lout    - longitud de la marca hacia fuera del marco
;;;    lin     - longitud de la marca hacia dentro del marco
;;;    lay     - capa
;;; ----------------------------------------------------------------
(defun RETICULA-mark (cx cy dx dy nox noy lout lin lay / dot)
  ;; Orientar (dx,dy) para que apunte hacia FUERA del borde
  (setq dot (+ (* dx nox) (* dy noy)))
  (if (< dot 0.0) (setq dx (- dx)  dy (- dy)  dot (- dot)))
  ;; Si la linea fuese casi paralela al borde, usar la normal
  (if (< dot 1.0e-6) (setq dx nox  dy noy))
  (RETICULA-tick
    (list (+ cx (* lout dx)) (+ cy (* lout dy)) 0.0)
    (list (- cx (* lin  dx)) (- cy (* lin  dy)) 0.0)
    lay)
)


;;; ----------------------------------------------------------------
;;;  RETICULA-lock  :  bloquea (flag=T) o desbloquea (flag=nil) una
;;;                    capa actuando sobre el bit 4 del grupo 70.
;;;    lay  - nombre de capa
;;;    flag - T para bloquear, nil para desbloquear
;;;  Devuelve T si la capa existe y se modifico, nil en caso contrario.
;;; ----------------------------------------------------------------
(defun RETICULA-lock (lay flag / e d f70)
  (if (setq e (tblobjname "LAYER" lay))
    (progn
      (setq d   (entget e)
            f70 (cdr (assoc 70 d))
            f70 (if flag
                  (logior f70 4)            ; activar bit 4 -> bloqueada
                  (logand f70 (~ 4))))      ; desactivar bit 4 -> desbloqueada
      (entmod (subst (cons 70 f70) (assoc 70 d) d))
      T
    )
    nil
  )
)


;;; ----------------------------------------------------------------
;;;  RETICULA-vpen  :  devuelve el VIEWPORT de la presentacion actual
;;;                    que CONTIENE el punto pt (coords. de papel), o
;;;                    nil si no hay ninguno.  (Mismo criterio que
;;;                    AUTOESC:)
;;;    - Descarta el viewport principal de papel (DXF 69 = 1).
;;;    - Si hay varios anidados/solapados, devuelve el de menor area.
;;;    - Ventanas recortadas no rectangulares: se usa su rectangulo
;;;      envolvente (centro 10, ancho 40, alto 41).
;;; ----------------------------------------------------------------
(defun RETICULA-vpen (pt / ss n ename ed cx cy w h a best besta x y)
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


;;; ================================================================
;;;  BORRARETICULA  :  desbloquea y elimina los objetos de MARCO COORDENADAS
;;; ================================================================
(defun c:BORRARETICULA ( / ss i)
  (if (tblsearch "LAYER" "MARCO COORDENADAS")
    (progn
      ;; Desbloquear la capa antes de poder borrar sus objetos
      (RETICULA-lock "MARCO COORDENADAS" nil)
      (setq ss (ssget "X" '((8 . "MARCO COORDENADAS"))))
      (if ss
        (progn
          (setq i 0)
          (while (< i (sslength ss))
            (entdel (ssname ss i))
            (setq i (1+ i))
          )
          (princ (strcat "\n" (itoa i) " objetos de MARCO COORDENADAS eliminados."))
        )
        (princ "\nNo hay objetos en la capa MARCO COORDENADAS.")
      )
    )
    (princ "\nLa capa MARCO COORDENADAS no existe.")
  )
  (princ)
)


;;; ================================================================
;;;  RETICULA  :  comando principal
;;; ================================================================
(defun c:RETICULA (/ ent ed pt-in osm
                     ps-cx ps-cy ps-w  ps-h
                     ms-cx ms-cy ms-h  ms-w
                     twist ct st X-vert
                     tA-dx tA-dy tB-dx tB-dy
                     vp-sc esc-den vp-num t51
                     p-bl p-br p-tl m-bl m-br m-tl ux uy vx vy theta
                     ps-x1 ps-y1 ps-x2 ps-y2
                     bx-half by-half
                     mx-min mx-max my-min my-max
                     step step-str resp
                     fx fy x y psx psy
                     a a-max b b-max
                     psx-top psx-bot psy-lft psy-rgt
                     n-x n-y lay txt tw cross-mrg
                     cnt-x cnt-y
                     axis-opt do-A do-B
                     etrs-bl-txt etrs-tr-txt etrs-w bl-box tr-box
                     TX-H TICK-OUT TICK-IN TX-X-OUT TX-Y-OUT
                     TICK-SM-OUT TICK-SM-IN CROSS-ARM
                     ETRS-TXT ETRS-GAP
                     ETRS-BL-H ETRS-BL-V ETRS-TR-H ETRS-TR-V)

  ;; Constantes de geometria (en unidades de papel)
  (setq TX-H        2.0   ; altura del texto
        TICK-OUT    1.0   ; tick FUERA  - bordes superior e izquierdo
        TICK-IN     3.0   ; tick DENTRO - bordes superior e izquierdo
        TX-X-OUT    2.0   ; texto superior: 1 ud. tras extremo del tick
        TX-Y-OUT    2.0   ; texto izquierdo: 1 ud. tras extremo del tick
        TICK-SM-OUT 0.2   ; tick corto FUERA  - bordes inferior y derecho
        TICK-SM-IN  0.4   ; tick corto DENTRO - bordes inferior y derecho
        CROSS-ARM   2.0   ; semilongitud de cada brazo de la cruz interior
        ETRS-TXT    "ETRS89" ; sistema de coordenadas (se antepone "X "/"Y ")
        ETRS-BL-H   2.0   ; inf-izq: separacion HORIZONTAL al vertice
        ETRS-BL-V   0.0   ; inf-izq: separacion VERTICAL al vertice
        ETRS-TR-H   0.0   ; sup-der: separacion HORIZONTAL al vertice
        ETRS-TR-V   3.0   ; sup-der: separacion VERTICAL al vertice
        ETRS-GAP    1.0)  ; holgura minima etiqueta-eje / coordenada (anti-solape)

  ;; ---- Verificar paper space ------------------------------------------
  (if (/= (getvar "TILEMODE") 0)
    (progn
      (alert "Ejecutar en Espacio Presentacion (Layout).")
      (exit)
    )
  )

  ;; ---- Seleccionar viewport: clic en su INTERIOR (como AUTOESC) -------
  ;;  El punto designa el viewport por CONTENCION, no por designacion del
  ;;  borde: basta hacer clic en cualquier lugar dentro de la ventana.
  ;;  No requiere precision, ignora polilineas superpuestas y no
  ;;  interfiere con SELECTIONCYCLING. OSNAP desactivado durante el prompt.
  (setq osm (getvar "OSMODE"))
  (setvar "OSMODE" 0)
  (setq ent nil)
  (while (null ent)
    (setq pt-in (getpoint "\nHaga clic dentro de la ventana grafica a etiquetar: "))
    (if pt-in
      (progn
        (setq ent (RETICULA-vpen pt-in))
        (if (null ent)
          (princ "\n  El punto no esta dentro de ninguna ventana grafica.")
        )
      )
      (princ "\n  Indique un punto dentro de la ventana grafica.")
    )
  )
  (setvar "OSMODE" osm)
  (setq ed (entget ent))

  ;; ---- Propiedades del viewport ---------------------------------------
  ;;  10 -> centro viewport en papel (x, y)
  ;;  40 -> ancho en papel
  ;;  41 -> alto en papel
  ;;  12 -> centro de vista en modelo (x, y)
  ;;  45 -> alto de vista en modelo
  ;;  51 -> angulo de giro (twist) en radianes
  (setq ps-cx (car  (cdr (assoc 10 ed)))
        ps-cy (cadr (cdr (assoc 10 ed)))
        ps-w  (cdr (assoc 40 ed))
        ps-h  (cdr (assoc 41 ed))
        ms-cx (car  (cdr (assoc 12 ed)))
        ms-cy (cadr (cdr (assoc 12 ed)))
        ms-h  (cdr (assoc 45 ed))
        vp-num (cdr (assoc 69 ed)))

  ;; ---- Transformacion modelo->papel a partir de las ESQUINAS REALES ---
  ;;  MVSETUP no actualiza DXF 51 y el signo de VIEWTWIST es ambiguo, asi
  ;;  que en lugar de fiarnos del angulo se leen las coordenadas reales de
  ;;  los vertices de la ventana: se entra al modelo, se activa la ventana
  ;;  y se transforman 3 esquinas de papel (PSDCS) a coordenadas de modelo
  ;;  (WCS) con TRANS. De esa geometria se deduce el giro SIN ambiguedad.
  (setq twist 0.0  m-bl nil  m-br nil  m-tl nil)
  (if (and vp-num (> vp-num 1))
    (if (not (vl-catch-all-error-p
              (vl-catch-all-apply (function (lambda () (command "_.MSPACE"))) nil)))
      (progn
        (if (> (getvar "CVPORT") 1)
          (progn
            (vl-catch-all-apply 'setvar (list "CVPORT" vp-num))
            (setq p-bl (list (- ps-cx (/ ps-w 2.0)) (- ps-cy (/ ps-h 2.0)) 0.0)
                  p-br (list (+ ps-cx (/ ps-w 2.0)) (- ps-cy (/ ps-h 2.0)) 0.0)
                  p-tl (list (- ps-cx (/ ps-w 2.0)) (+ ps-cy (/ ps-h 2.0)) 0.0))
            (setq m-bl (vl-catch-all-apply 'trans
                         (list (vl-catch-all-apply 'trans (list p-bl 3 2)) 2 0))
                  m-br (vl-catch-all-apply 'trans
                         (list (vl-catch-all-apply 'trans (list p-br 3 2)) 2 0))
                  m-tl (vl-catch-all-apply 'trans
                         (list (vl-catch-all-apply 'trans (list p-tl 3 2)) 2 0)))
            (if (not (and (listp m-bl) (listp m-br) (listp m-tl)
                          (not (vl-catch-all-error-p m-bl))
                          (not (vl-catch-all-error-p m-br))
                          (not (vl-catch-all-error-p m-tl))))
              (setq m-bl nil)
            )
          )
        )
        (command "_.PSPACE")
      )
    )
  )

  (if m-bl
    ;; --- Transformacion deducida de las esquinas reales --------------
    (progn
      (setq ux (- (car  m-br) (car  m-bl))   ; borde inferior (->papel +X)
            uy (- (cadr m-br) (cadr m-bl))
            vx (- (car  m-tl) (car  m-bl))   ; borde izquierdo (->papel +Y)
            vy (- (cadr m-tl) (cadr m-bl)))
      (setq theta (atan (- uy) ux))          ; giro modelo->papel (CCW, rad)
      (setq ct (cos theta)
            st (sin theta))
      ;; centro del modelo = centro del rectangulo de esquinas
      (setq ms-cx (+ (car  m-bl) (* 0.5 ux) (* 0.5 vx))
            ms-cy (+ (cadr m-bl) (* 0.5 uy) (* 0.5 vy)))
      (setq twist theta)
    )
    ;; --- Respaldo: DXF 51 (si TRANS no estuvo disponible) -----------
    (progn
      (setq t51 (cdr (assoc 51 ed)))
      (if (and t51 (numberp t51)) (setq twist (float t51)))
      (setq ct (cos twist)
            st (- (sin twist)))
    )
  )

  (if (or (null ps-w) (null ps-h) (null ms-h) (zerop ms-h))
    (progn
      (alert "No se pudieron leer los datos del viewport.\nVerifique que el viewport este activo y configurado.")
      (exit)
    )
  )

  ;; ---- Escala y bordes del viewport en papel --------------------------
  (setq vp-sc   (/ ps-h ms-h)
        ms-w    (/ ps-w vp-sc)
        esc-den (/ 1.0 vp-sc))

  (setq ps-x1 (- ps-cx (/ ps-w 2.0))
        ps-y1 (- ps-cy (/ ps-h 2.0))
        ps-x2 (+ ps-cx (/ ps-w 2.0))
        ps-y2 (+ ps-cy (/ ps-h 2.0)))

  ;; ---- Bounding box del modelo visible (teniendo en cuenta el giro) ---
  ;;  Al girar theta, el area del viewport abarca un rango mayor en el
  ;;  sistema de coordenadas del modelo. Se calcula el rectangulo
  ;;  envolvente axis-aligned del viewport rotado.
  (setq bx-half (+ (* ms-w 0.5 (abs ct)) (* ms-h 0.5 (abs st)))
        by-half (+ (* ms-w 0.5 (abs st)) (* ms-h 0.5 (abs ct))))
  (setq mx-min (- ms-cx bx-half)  mx-max (+ ms-cx bx-half)
        my-min (- ms-cy by-half)  my-max (+ ms-cy by-half))

  ;; ---- Flag de orientacion: que eje genera lineas verticales en papel -
  ;;  Transformacion modelo->papel:
  ;;    psx = ps_cx + vp_sc * [(mx-ms_cx)*ct - (my-ms_cy)*st]
  ;;    psy = ps_cy + vp_sc * [(mx-ms_cx)*st + (my-ms_cy)*ct]
  ;;
  ;;  Para const-X (mx=val): psy varia con my -> la linea es "oblicua"
  ;;    si |ct|>=|st| la variacion vertical domina -> linea mas vertical
  ;;  X-vert = T   -> const-X generan lineas verticales  (|ct| >= |st|)
  ;;  X-vert = nil -> const-Y generan lineas verticales  (|st| >  |ct|)
  (setq X-vert (>= (abs ct) (abs st)))

  ;; ---- Etiquetas de eje "X/Y ETRS89": texto y caja (posicion FIJA) -----
  ;;  Se calculan aqui (antes de los loops de coordenadas) porque su
  ;;  posicion es fija en el marco y las etiquetas de coordenada cercanas
  ;;  a cada esquina deben poder comprobar si invadirian su caja.
  ;;    Superior derecha : identifica el eje del borde superior.
  ;;    Inferior izquierda : identifica el eje del borde izquierdo.
  (setq etrs-tr-txt (strcat (if X-vert "X " "Y ") ETRS-TXT)
        etrs-bl-txt (strcat (if X-vert "Y " "X ") ETRS-TXT))
  (setq etrs-w  (RETICULA-twidth etrs-tr-txt TX-H)
        tr-box  (RETICULA-box (- ps-x2 ETRS-TR-H) (+ ps-y2 ETRS-TR-V) etrs-w TX-H 2 2))
  (setq etrs-w  (RETICULA-twidth etrs-bl-txt TX-H)
        bl-box  (RETICULA-box (- ps-x1 ETRS-BL-H) (+ ps-y1 ETRS-BL-V) etrs-w TX-H 2 1))

  ;; ---- Direccion de las marcas del marco (paralelas a la cuadricula) --
  ;;  Cada rayita sigue la direccion en papel de la linea de cuadricula
  ;;  que la genera, de modo que acompane a los brazos de las cruces:
  ;;    direccion eje-X del modelo en papel : ( ct, st)
  ;;    direccion eje-Y del modelo en papel : (-st, ct)
  ;;  Loop A (sup/inf) marca la coordenada de lineas verticales en papel;
  ;;  Loop B (izq/der) marca la coordenada de lineas horizontales.
  (setq tA-dx (if X-vert (- st) ct)   tA-dy (if X-vert ct st)
        tB-dx (if X-vert ct (- st))   tB-dy (if X-vert st ct))

  ;; ---- Margen de las cruces -------------------------------------------
  ;;  Semi-extension (en papel) de una cruz en X o en Y. Una cruz solo
  ;;  se dibuja si su caja [psx +/- cross-mrg] x [psy +/- cross-mrg] cabe
  ;;  estrictamente dentro de la ventana (no toca el marco).
  (setq cross-mrg (* CROSS-ARM (max (abs ct) (abs st))))

  ;; ---- Informar al usuario --------------------------------------------
  (princ (strcat "\n  Escala          : 1:" (rtos esc-den 2 0)))
  (princ (strcat "\n  Giro de vista   : "
                 (rtos (* twist (/ 180.0 pi)) 2 2) " grados"
                 (if (< (abs twist) 1.0e-6) " (sin rotacion)" "")))
  (princ (strcat "\n  Extension X     : " (RETICULA-fmt (fix mx-min))
                 " a " (RETICULA-fmt (fix mx-max))))
  (princ (strcat "\n  Extension Y     : " (RETICULA-fmt (fix my-min))
                 " a " (RETICULA-fmt (fix my-max))))

  ;; ---- Pedir paso de la reticula (obligatorio, sin valor por defecto) --
  (setq step nil)
  (while (null step)
    (setq step-str
      (getstring "\n  Paso [100/200/500/1.000/2.000/5.000/Personalizado]: "))
    (cond
      ((= step-str "")
       (princ "\n  Debe introducir un valor o escribir 'Personalizado'."))
      ((= step-str "100")        (setq step 100.0))
      ((= step-str "200")        (setq step 200.0))
      ((= step-str "500")        (setq step 500.0))
      ((or (= step-str "1000")
           (= step-str "1.000")) (setq step 1000.0))
      ((or (= step-str "2000")
           (= step-str "2.000")) (setq step 2000.0))
      ((or (= step-str "5000")
           (= step-str "5.000")) (setq step 5000.0))
      ((= (strcase step-str) "PERSONALIZADO")
       (initget 6)
       (setq step (float (getreal "\n  Paso personalizado (m): "))))
      (T
       (setq step (atof step-str))
       (if (<= step 0.0)
         (progn
           (setq step nil)
           (princ "\n  Valor no valido. Introduzca un numero positivo.")
         )
       ))
    )
  )

  ;; ---- Que bordes marcar (por defecto, ambos ejes) --------------------
  ;;  Horizontal = bordes superior + inferior (Loop A)
  ;;  Vertical   = bordes izquierdo + derecho (Loop B)
  ;;  El texto aclaratorio va FUERA de los corchetes: los parentesis
  ;;  dentro de [] rompen los botones de palabra clave (insertan un guion).
  ;;  Con corchetes limpios, AutoCAD resalta la inicial (A/H/V) y el boton
  ;;  inserta la palabra y confirma.
  (princ "\n  Horizontal = bordes superior e inferior ; Vertical = bordes izquierdo y derecho")
  (initget "Ambos Horizontal Vertical")
  (setq axis-opt (getkword
    "\n  Bordes a marcar [Ambos/Horizontal/Vertical] <Ambos>: "))
  (if (null axis-opt) (setq axis-opt "Ambos"))
  (setq do-A (or (= axis-opt "Ambos") (= axis-opt "Horizontal"))
        do-B (or (= axis-opt "Ambos") (= axis-opt "Vertical")))

  ;; ---- Estimacion de ticks y advertencia si hay demasiados ------------
  (setq fx (RETICULA-ceil mx-min step)
        fy (RETICULA-ceil my-min step))

  (setq n-x (if (<= fx mx-max) (1+ (fix (/ (- mx-max fx) step))) 0)
        n-y (if (<= fy my-max) (1+ (fix (/ (- my-max fy) step))) 0))

  (if (or (> n-x 80) (> n-y 80))
    (progn
      (initget "Si No")
      (setq resp (getkword
        (strcat "\n  ATENCION: se crearan aprox. " (itoa n-x) " x " (itoa n-y)
                " ticks. Continuar? [Si/No] <Si>: ")))
      (if (= resp "No")
        (progn (princ "\nOperacion cancelada.") (exit))
      )
    )
  )

  ;; ---- Crear capa MARCO COORDENADAS si no existe; si existe, desbloquear --
  (setq lay "MARCO COORDENADAS")
  (if (null (tblsearch "LAYER" lay))
    (entmake (list
      '(0   . "LAYER")
      '(100 . "AcDbSymbolTableRecord")
      '(100 . "AcDbLayerTableRecord")
      (cons 2 lay)
      '(70  . 0)
      '(62  . 7)           ; color negro
      '(6   . "Continuous")
    ))
    ;; Si la capa ya existia (quiza bloqueada de una pasada anterior),
    ;; se desbloquea para poder crear las nuevas entidades.
    (RETICULA-lock lay nil)
  )

  ;; ================================================================
  ;;  LOOP A -- Ticks en borde SUPERIOR (primario) e INFERIOR (corto)
  ;;
  ;;  Itera la coordenada que genera lineas VERTICALES en papel:
  ;;    X-vert=T   -> itera modelo-X  (ct != 0)
  ;;    X-vert=nil -> itera modelo-Y  (st != 0)
  ;;
  ;;  Texto (solo borde superior): CENTRO (72=1, 73=0), a TX-X-OUT sobre borde.
  ;;  Se OMITE el texto si se saldria por los lados de la ventana.
  ;; ================================================================
  (setq cnt-x 0  cnt-y 0)
  (setq a     (RETICULA-ceil (if X-vert mx-min my-min) step)
        a-max (if X-vert mx-max my-max))

  (while (and do-A (<= a (+ a-max 1.0e-6)))

    ;; Posicion en borde SUPERIOR (ps-y2)
    (if X-vert
      (setq psx-top (- (+ ps-cx (/ (* vp-sc (- a ms-cx)) ct))
                       (/ (* (- ps-y2 ps-cy) st) ct)))
      (setq psx-top (- (+ ps-cx (/ (* (- ps-y2 ps-cy) ct) st))
                       (/ (* vp-sc (- a ms-cy)) st)))
    )

    (if (and (<= ps-x1 psx-top) (<= psx-top ps-x2))
      (progn
        (RETICULA-mark psx-top ps-y2 tA-dx tA-dy 0.0 1.0
                       TICK-OUT TICK-IN lay)
        (setq txt (RETICULA-fmt (fix a))
              tw  (RETICULA-twidth txt TX-H))
        ;; Texto centrado: omitir si rebasa el borde izq/der de la ventana
        ;; o si invadiria la etiqueta de eje superior-derecha (anti-solape).
        (if (and (>= (- psx-top (* 0.5 tw)) ps-x1)
                 (<= (+ psx-top (* 0.5 tw)) ps-x2)
                 (not (RETICULA-bovl
                        (RETICULA-box psx-top (+ ps-y2 TX-X-OUT) tw TX-H 1 0)
                        tr-box ETRS-GAP)))
          (RETICULA-txt (list psx-top (+ ps-y2 TX-X-OUT) 0.0) TX-H txt 1 0 lay)
        )
        (setq cnt-x (1+ cnt-x))
      )
    )

    ;; Posicion en borde INFERIOR (ps-y1)
    (if X-vert
      (setq psx-bot (- (+ ps-cx (/ (* vp-sc (- a ms-cx)) ct))
                       (/ (* (- ps-y1 ps-cy) st) ct)))
      (setq psx-bot (- (+ ps-cx (/ (* (- ps-y1 ps-cy) ct) st))
                       (/ (* vp-sc (- a ms-cy)) st)))
    )

    (if (and (<= ps-x1 psx-bot) (<= psx-bot ps-x2))
      (RETICULA-mark psx-bot ps-y1 tA-dx tA-dy 0.0 -1.0
                     TICK-SM-OUT TICK-SM-IN lay)
    )

    (setq a (+ a step))
  )

  ;; ================================================================
  ;;  LOOP B -- Ticks en borde IZQUIERDO (primario) y DERECHO (corto)
  ;;
  ;;  Itera la coordenada que genera lineas HORIZONTALES en papel:
  ;;    X-vert=T   -> itera modelo-Y  (ct != 0)
  ;;    X-vert=nil -> itera modelo-X  (st != 0)
  ;;
  ;;  Texto (solo borde izquierdo): DERECHA-MEDIO (72=2, 73=2).
  ;;  Se OMITE el texto si se saldria por arriba/abajo de la ventana.
  ;; ================================================================
  (setq b     (RETICULA-ceil (if X-vert my-min mx-min) step)
        b-max (if X-vert my-max mx-max))

  (while (and do-B (<= b (+ b-max 1.0e-6)))

    ;; Posicion en borde IZQUIERDO (ps-x1)
    (if X-vert
      (setq psy-lft (+ (+ ps-cy (/ (* vp-sc (- b ms-cy)) ct))
                       (/ (* (- ps-x1 ps-cx) st) ct)))
      (setq psy-lft (+ (+ ps-cy (/ (* vp-sc (- b ms-cx)) st))
                       (/ (* (- ps-cx ps-x1) ct) st)))
    )

    (if (and (<= ps-y1 psy-lft) (<= psy-lft ps-y2))
      (progn
        (RETICULA-mark ps-x1 psy-lft tB-dx tB-dy -1.0 0.0
                       TICK-OUT TICK-IN lay)
        (setq txt (RETICULA-fmt (fix b))
              tw  (RETICULA-twidth txt TX-H))
        ;; Texto medio vertical: omitir si rebasa el borde sup/inf de la
        ;; ventana o si invadiria la etiqueta de eje inferior-izquierda
        ;; (anti-solape).
        (if (and (>= (- psy-lft (* 0.5 TX-H)) ps-y1)
                 (<= (+ psy-lft (* 0.5 TX-H)) ps-y2)
                 (not (RETICULA-bovl
                        (RETICULA-box (- ps-x1 TX-Y-OUT) psy-lft tw TX-H 2 2)
                        bl-box ETRS-GAP)))
          (RETICULA-txt (list (- ps-x1 TX-Y-OUT) psy-lft 0.0) TX-H txt 2 2 lay)
        )
        (setq cnt-y (1+ cnt-y))
      )
    )

    ;; Posicion en borde DERECHO (ps-x2)
    (if X-vert
      (setq psy-rgt (+ (+ ps-cy (/ (* vp-sc (- b ms-cy)) ct))
                       (/ (* (- ps-x2 ps-cx) st) ct)))
      (setq psy-rgt (+ (+ ps-cy (/ (* vp-sc (- b ms-cx)) st))
                       (/ (* (- ps-cx ps-x2) ct) st)))
    )

    (if (and (<= ps-y1 psy-rgt) (<= psy-rgt ps-y2))
      (RETICULA-mark ps-x2 psy-rgt tB-dx tB-dy 1.0 0.0
                     TICK-SM-OUT TICK-SM-IN lay)
    )

    (setq b (+ b step))
  )

  ;; ================================================================
  ;;  CRUCES EN INTERSECCIONES X/Y
  ;;
  ;;  Los brazos siguen los ejes del modelo proyectados en papel:
  ;;    Brazo eje-X del modelo: direccion (ct, st)
  ;;    Brazo eje-Y del modelo: direccion (-st, ct)
  ;;  Una cruz solo se dibuja si CABE ENTERA dentro de la ventana
  ;;  (su caja envolvente +/- cross-mrg no toca ni rebasa el marco).
  ;; ================================================================
  (setq y fy)
  (while (<= y (+ my-max 1.0e-6))
    (setq x fx)
    (while (<= x (+ mx-max 1.0e-6))
      (setq psx (+ ps-cx (* vp-sc (- (* (- x ms-cx) ct) (* (- y ms-cy) st))))
            psy (+ ps-cy (* vp-sc (+ (* (- x ms-cx) st) (* (- y ms-cy) ct)))))
      (if (and (> (- psx cross-mrg) ps-x1) (< (+ psx cross-mrg) ps-x2)
               (> (- psy cross-mrg) ps-y1) (< (+ psy cross-mrg) ps-y2))
        (progn
          ;; Brazo en direccion X del modelo: (ct, st)
          (RETICULA-tick
            (list (- psx (* CROSS-ARM ct)) (- psy (* CROSS-ARM st)) 0.0)
            (list (+ psx (* CROSS-ARM ct)) (+ psy (* CROSS-ARM st)) 0.0) lay)
          ;; Brazo en direccion Y del modelo: (-st, ct)
          (RETICULA-tick
            (list (+ psx (* CROSS-ARM st)) (- psy (* CROSS-ARM ct)) 0.0)
            (list (- psx (* CROSS-ARM st)) (+ psy (* CROSS-ARM ct)) 0.0) lay)
        )
      )
      (setq x (+ x step))
    )
    (setq y (+ y step))
  )

  ;; ================================================================
  ;;  ETIQUETAS DE EJE "X ETRS89" / "Y ETRS89" EN LOS MARGENES
  ;;
  ;;  Se etiqueta SIEMPRE la diagonal (texto y caja ya calculados antes
  ;;  de los loops, en etrs-tr-txt/tr-box y etrs-bl-txt/bl-box):
  ;;    Superior derecha   : eje del borde SUPERIOR,
  ;;                         just. medio-derecha (72=2,73=2),
  ;;                         (ETRS-TR-H izq, ETRS-TR-V arriba) del vert. sup-der.
  ;;    Inferior izquierda : eje del borde IZQUIERDO,
  ;;                         just. inferior-derecha (72=2,73=1),
  ;;                         (ETRS-BL-H izq, ETRS-BL-V arriba) del vert. inf-izq.
  ;;
  ;;  El texto identifica la coordenada del modelo que muestra cada eje:
  ;;    X-vert=T   (giro ~0/180) : borde superior = X -> "X ETRS89"
  ;;                               borde izquierdo = Y -> "Y ETRS89"
  ;;    X-vert=nil (giro ~90/270): al reves.
  ;;
  ;;  Politica anti-solape: estas etiquetas tienen posicion FIJA (no
  ;;  compiten por hueco); son las etiquetas de COORDENADA cercanas a
  ;;  cada esquina las que se omiten si invadirian su caja (ver Loop A
  ;;  y Loop B), conservando siempre su marca.
  ;; ================================================================
  ;; Superior derecha: eje del borde superior
  (RETICULA-txt (list (- ps-x2 ETRS-TR-H) (+ ps-y2 ETRS-TR-V) 0.0)
                TX-H etrs-tr-txt 2 2 lay)
  ;; Inferior izquierda: eje del borde izquierdo
  (RETICULA-txt (list (- ps-x1 ETRS-BL-H) (+ ps-y1 ETRS-BL-V) 0.0)
                TX-H etrs-bl-txt 2 1 lay)

  ;; ---- Bloquear la capa para proteger la reticula ---------------------
  (RETICULA-lock lay T)

  ;; ---- Regenerar y mensaje final --------------------------------------
  (command "_.REGEN")
  (princ (strcat
    "\nReticula creada (v6):"
    "\n  Paso      : " (RETICULA-fmt (fix step)) " m"
    "\n  Bordes    : " axis-opt
    "\n  Ticks sup : " (itoa cnt-x)
    "\n  Ticks izq : " (itoa cnt-y)
    "\n  Etiquetas : " etrs-tr-txt " (sup-der) / " etrs-bl-txt " (inf-izq)"
    "\n  Capa      : " lay " (BLOQUEADA)"
    "\n  (Ejecuta BORRARETICULA para desbloquear y eliminarla)"
  ))
  (princ)
)
;;; ================================================================
;;;  fin de RETICULA.lsp
;;; ================================================================
