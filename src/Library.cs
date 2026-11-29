// =====================================================================
//  Foad Pen — bibliothèque de formules et de symboles
//  (hydrologie, hydrogéologie, géomorphologie/géosciences, statistiques)
// =====================================================================
namespace FoadPen
{
    public static class Library
    {
        // { catégorie, nom, formule (syntaxe LaTeX simplifiée) }
        public static readonly string[][] Formulas =
        {
            new[] { "Hydrologie", "Bilan hydrologique", @"P = ETR + R + I + \Delta S" },
            new[] { "Hydrologie", "Coefficient de ruissellement", @"C = \frac{R}{P}" },
            new[] { "Hydrologie", "Méthode rationnelle (Q en m³/s, i en mm/h, A en km²)", @"Q_p = \frac{C \cdot i \cdot A}{3,6}" },
            new[] { "Hydrologie", "Débit spécifique", @"q = \frac{Q}{A}" },
            new[] { "Hydrologie", "Lame d'eau écoulée", @"L_e = \frac{V}{A}" },
            new[] { "Hydrologie", "Volume écoulé (intégrale de l'hydrogramme)", @"V = \int_{t_1}^{t_2} Q(t)\,dt" },
            new[] { "Hydrologie", "Pluie moyenne arithmétique", @"\bar{P} = \frac{1}{n}\sum_{i=1}^{n} P_i" },
            new[] { "Hydrologie", "Pluie moyenne de Thiessen", @"\bar{P} = \frac{\sum_{i=1}^{n} A_i P_i}{\sum_{i=1}^{n} A_i}" },
            new[] { "Hydrologie", "Indice de compacité de Gravelius", @"K_G = \frac{P}{2\sqrt{\pi A}} \approx 0,28\,\frac{P}{\sqrt{A}}" },
            new[] { "Hydrologie", "Rectangle équivalent (longueur)", @"L = \frac{K_G\sqrt{A}}{1,12}\left(1 + \sqrt{1 - \left(\frac{1,12}{K_G}\right)^2}\right)" },
            new[] { "Hydrologie", "Densité de drainage", @"D_d = \frac{\sum L_i}{A}" },
            new[] { "Hydrologie", "Temps de concentration (Kirpich, L en m, tc en min)", @"t_c = 0,0195\,L^{0,77}\,S^{-0,385}" },
            new[] { "Hydrologie", "Temps de concentration (Giandotti, tc en h)", @"t_c = \frac{4\sqrt{A} + 1,5\,L}{0,8\sqrt{H_{\text{moy}} - H_{\text{min}}}}" },
            new[] { "Hydrologie", "ETR de Turc", @"ETR = \frac{P}{\sqrt{0,9 + \frac{P^2}{L^2}}}" },
            new[] { "Hydrologie", "Turc : pouvoir évaporant L", @"L = 300 + 25\,T + 0,05\,T^3" },
            new[] { "Hydrologie", "ETR de Coutagne", @"ETR = P - \lambda P^2 \quad \lambda = \frac{1}{0,8 + 0,14\,T}" },
            new[] { "Hydrologie", "ETP de Thornthwaite", @"ETP = 16\left(\frac{10\,T}{I}\right)^{a}" },
            new[] { "Hydrologie", "Débit (vitesse × section)", @"Q = V \cdot S" },
            new[] { "Hydrologie", "Formule de Manning", @"V = \frac{1}{n}\,R_h^{2/3}\,I^{1/2}" },
            new[] { "Hydrologie", "Formule de Manning-Strickler", @"V = K_s\,R_h^{2/3}\,I^{1/2}" },
            new[] { "Hydrologie", "Rayon hydraulique", @"R_h = \frac{S_m}{P_m}" },
            new[] { "Hydrologie", "Courbe de tarage", @"Q = a\,(H - H_0)^{b}" },
            new[] { "Hydrologie", "Tarissement (loi de Maillet)", @"Q_t = Q_0\,e^{-\alpha t}" },
            new[] { "Hydrologie", "Période de retour", @"T = \frac{1}{1 - F(x)}" },
            new[] { "Hydrologie", "Loi de Gumbel", @"F(x) = e^{-e^{-\frac{x - x_0}{s}}}" },
            new[] { "Hydrologie", "Fréquence empirique (Weibull)", @"F_i = \frac{i}{n + 1}" },

            new[] { "Hydrogéologie", "Loi de Darcy", @"Q = K \cdot A \cdot \frac{\Delta h}{L}" },
            new[] { "Hydrogéologie", "Vitesse de Darcy", @"q = -K\,\frac{dh}{dl}" },
            new[] { "Hydrogéologie", "Vitesse effective", @"v_e = \frac{q}{n_e}" },
            new[] { "Hydrogéologie", "Gradient hydraulique", @"i = \frac{h_1 - h_2}{L}" },
            new[] { "Hydrogéologie", "Charge hydraulique", @"h = z + \frac{p}{\rho\,g}" },
            new[] { "Hydrogéologie", "Transmissivité", @"T = K \cdot e" },
            new[] { "Hydrogéologie", "Coefficient d'emmagasinement", @"S = \frac{\Delta V}{A\,\Delta h}" },
            new[] { "Hydrogéologie", "Dupuit (nappe libre)", @"Q = \frac{\pi K\,(H^2 - h^2)}{\ln\frac{R}{r}}" },
            new[] { "Hydrogéologie", "Thiem (nappe captive)", @"Q = \frac{2\pi T\,(h_2 - h_1)}{\ln\frac{r_2}{r_1}}" },
            new[] { "Hydrogéologie", "Theis", @"s = \frac{Q}{4\pi T}\,W(u) \quad u = \frac{r^2 S}{4\,T\,t}" },
            new[] { "Hydrogéologie", "Cooper-Jacob", @"s = \frac{0,183\,Q}{T}\,\log\frac{2,25\,T\,t}{r^2 S}" },
            new[] { "Hydrogéologie", "Porosité", @"n = \frac{V_v}{V_t}" },

            new[] { "Géosciences", "Pente moyenne", @"I = \frac{\Delta H}{L}" },
            new[] { "Géosciences", "Indice de pente global", @"I_g = \frac{H_5 - H_{95}}{L}" },
            new[] { "Géosciences", "Dénivelée spécifique", @"D_s = I_g\,\sqrt{A}" },
            new[] { "Géosciences", "Rapport de confluence (Horton)", @"R_c = \frac{N_u}{N_{u+1}}" },
            new[] { "Géosciences", "Loi de Stokes (sédimentation)", @"v = \frac{2}{9}\,\frac{(\rho_s - \rho_f)\,g\,r^2}{\mu}" },
            new[] { "Géosciences", "Masse volumique", @"\rho = \frac{m}{V}" },
            new[] { "Géosciences", "Théorème de Bernoulli", @"z + \frac{p}{\rho g} + \frac{v^2}{2g} = \text{cte}" },
            new[] { "Géosciences", "Pression hydrostatique", @"p = \rho\,g\,h" },

            new[] { "Statistiques", "Moyenne", @"\bar{x} = \frac{1}{n}\sum_{i=1}^{n} x_i" },
            new[] { "Statistiques", "Écart-type", @"\sigma = \sqrt{\frac{1}{n-1}\sum_{i=1}^{n}(x_i - \bar{x})^2}" },
            new[] { "Statistiques", "Coefficient de variation", @"C_v = \frac{\sigma}{\bar{x}}" },
            new[] { "Statistiques", "Coefficient de corrélation", @"r = \frac{\sum (x_i - \bar{x})(y_i - \bar{y})}{\sqrt{\sum (x_i - \bar{x})^2 \sum (y_i - \bar{y})^2}}" },
            new[] { "Statistiques", "Droite de régression", @"y = a\,x + b" },
            new[] { "Statistiques", "Équation du second degré", @"x = \frac{-b \pm \sqrt{b^2 - 4ac}}{2a}" },
            new[] { "Statistiques", "Logarithme décimal", @"\log_{10} x = \frac{\ln x}{\ln 10}" },
            new[] { "Statistiques", "Théorème de Pythagore", @"c^2 = a^2 + b^2" },
            new[] { "Statistiques", "Aire du disque", @"A = \pi r^2" },
        };

        // Symboles proposés dans le panneau « Maths » (insérés dans le texte en cours ou posés seuls)
        public static readonly string[] SymbolGroups =
        {
            "Grec|α β γ δ ε θ λ μ ν π ρ σ τ φ ψ ω Γ Δ Θ Λ Π Σ Φ Ψ Ω",
            "Opérateurs|± × ÷ · √ ∛ ∑ ∏ ∫ ∮ ∂ ∇ ∞ ′ ″ ° ‰ %",
            "Relations|= ≠ ≈ ≃ ≡ < > ≤ ≥ ≪ ≫ ∝ → ← ↔ ⇒ ⇔ ↑ ↓",
            "Ensembles|∈ ∉ ⊂ ⊆ ∪ ∩ ∅ ∀ ∃ ℕ ℤ ℝ",
            "Exposants|⁰ ¹ ² ³ ⁴ ⁵ ⁶ ⁷ ⁸ ⁹ ⁻ ⁺ ⁿ ₀ ₁ ₂ ₃ ₄ ₅ ₆ ₇ ₈ ₉ ᵢ ₙ",
            "Unités|m³/s mm/h km² m/s °C ‰ hm³ L/s t/ha µm Å",
            "Géométrie|∠ ⊥ ∥ △ □ ○ ½ ¼ ¾ ⅓",
        };

        // Modèles proposés par l'éditeur de formules : { libellé, texte à insérer }
        public static readonly string[][] Templates =
        {
            new[] { "a/b  fraction", @"\frac{a}{b}" },
            new[] { "x²  puissance", @"^{2}" },
            new[] { "xᵢ  indice", @"_{i}" },
            new[] { "√  racine", @"\sqrt{x}" },
            new[] { "ⁿ√  racine n", @"\sqrt[n]{x}" },
            new[] { "∑  somme", @"\sum_{i=1}^{n}" },
            new[] { "∫  intégrale", @"\int_{a}^{b}" },
            new[] { "( )  parenthèses", @"\left( \right)" },
            new[] { "x̄  moyenne", @"\bar{x}" },
            new[] { "v⃗  vecteur", @"\vec{v}" },
            new[] { "Δ", @"\Delta " },
            new[] { "π", @"\pi " },
            new[] { "λ", @"\lambda " },
            new[] { "ρ", @"\rho " },
            new[] { "σ", @"\sigma " },
            new[] { "μ", @"\mu " },
            new[] { "α", @"\alpha " },
            new[] { "θ", @"\theta " },
            new[] { "±", @"\pm " },
            new[] { "×", @"\times " },
            new[] { "·", @"\cdot " },
            new[] { "≈", @"\approx " },
            new[] { "≤", @"\leq " },
            new[] { "≥", @"\geq " },
            new[] { "≠", @"\neq " },
            new[] { "∞", @"\infty " },
            new[] { "∂", @"\partial " },
            new[] { "→", @"\to " },
            new[] { "ln", @"\ln " },
            new[] { "log", @"\log " },
            new[] { "texte", @"\text{mot}" },
        };
    }
}
