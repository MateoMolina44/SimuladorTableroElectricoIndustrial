# PHYSICS.md — Modelo matemático

Sistema trifásico 380 V, 50 Hz. Cuatro submodelos acoplados, resueltos en cada paso fijo.

## 1. Corriente de carga
I = P / (√3 · V · cosφ · η)

## 2. Caída de tensión
ΔV% = (√3 · I · L · ρ(T) · cosφ) / (S · V) · 100
ρ(T) = ρ₂₀ · [1 + α · (T − 20)]  — Cu: ρ₂₀ = 0,0178 Ω·mm²/m, α = 0,00393 /°C

## 3. Térmico (Joule) — cable y borne
C_th · dT/dt = I² · (R_cable + R_contacto) − (T − T_amb) / R_th
Integración: Euler explícito con sub-steps (dt ≤ τ/10, τ = C_th · R_th).

### Resistencia de contacto vs torque [ABIERTO: curva exacta]
R_contacto(τ) = R_min + (R_max − R_min) · e^(−k·(τ − τ_min)), con τ en [0,2; 2,5] N·m.

## 4. Protección termomagnética
- Térmico: dθ/dt = (I/I_n)² − 1 si I > I_n (si no, θ se enfría) → dispara si θ ≥ θ_max.
- Magnético: dispara instantáneo si I ≥ k_m · I_n.
  - Curva B: k_m = 3–5 · C: 5–10 · D: 10–20 (IEC 60898).

## 5. Regla de coordinación
I_b ≤ I_n ≤ I_z (I_z según sección, método de instalación y T_amb).

## 6. Referencias
- IEC 60898-1 (interruptores automáticos), IEC 60364-5-52 (capacidad de conductores),
  AEA 90364 (Reglamentación Argentina).
