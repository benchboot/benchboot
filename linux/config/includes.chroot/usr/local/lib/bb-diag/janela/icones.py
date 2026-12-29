"""Ícones de traço da marca, com a cor já aplicada: o GTK não recolore ícone feito só de traços."""
from html import escape

from gi.repository import Gdk, GLib, Gtk

TRACOS = {
    "inicio": '<path d="M4 11 L12 4 L20 11 V20 H4 Z"/>',
    "discos": '<rect x="4" y="4" width="16" height="16" rx="2"/><circle cx="12" cy="11" r="4"/><path d="M8 17 h8"/>',
    "bateria": '<rect x="3" y="7" width="16" height="10" rx="2"/><path d="M22 11 v2 M7 10 v4 M11 10 v4"/>',
    "video": '<rect x="3" y="4" width="18" height="12" rx="2"/><path d="M8 20 h8 M12 16 v4"/>',
    "cpu": '<rect x="7" y="7" width="10" height="10" rx="1"/><path d="M10 3 v4 M14 3 v4 M10 17 v4 M14 17 v4 M3 10 h4 M3 14 h4 M17 10 h4 M17 14 h4"/>',
    "fonte": '<path d="M13 3 L6 13 h5 l-1 8 l8 -11 h-6 Z"/>',
    "sensores": '<path d="M10 13.5 V5 a2 2 0 0 1 4 0 V13.5 a4 4 0 1 1 -4 0 Z M12 9 v7"/>',
    "historico": '<circle cx="12" cy="12" r="9"/><path d="M12 7 v5 l4 2"/>',
    "cadeado": '<rect x="5" y="11" width="14" height="9" rx="2"/><path d="M8 11 V8 a4 4 0 0 1 8 0 v3"/>',
    "inventario": '<path d="M9 6 h11 M9 12 h11 M9 18 h11 M4.5 6 v0.1 M4.5 12 v0.1 M4.5 18 v0.1"/>',
    "laudos": '<path d="M6 3 h8 l4 4 v14 H6 Z M9 12 h6 M9 16 h6"/>',
    "pendrive": '<path d="M8 3 h8 v6 H8 Z M6 9 h12 v12 H6 Z"/>',
    "ruim": '<circle cx="12" cy="12" r="9"/><path d="M9 9 l6 6 M15 9 l-6 6"/>',
    "atencao": '<path d="M12 4 L21 20 H3 Z M12 10 v4 M12 17 v0.1"/>',
    "bom": '<circle cx="12" cy="12" r="9"/><path d="M8 12 l3 3 l5 -6"/>',
    "neutro": '<circle cx="12" cy="12" r="9"/><path d="M8 12 h8"/>',
}
MARCA = ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64" width="128" height="128">'
         '<rect width="64" height="64" rx="14" fill="#A8441D"/>'
         '<g fill="none" stroke="#F7F4EE" stroke-width="7" stroke-linecap="round"><path d="M21 7 V35"/>'
         '<path d="M29.06 24.78 A16 16 0 1 1 18.01 39.44"/></g><path d="M25 40 h3.5 l2.5 -5 l4 10 l2.5 -5 h3.5" fill="none" '
         'stroke="#FFB020" stroke-width="4" stroke-linecap="round" stroke-linejoin="round"/></svg>')
CORES = {"ruim": "#F28B82", "atencao": "#FFB020", "bom": "#6CC48A", "neutro": "#B4AFA6", "ausente": "#B4AFA6"}


def _imagem(svg, tamanho):
    imagem = Gtk.Image(pixel_size=tamanho, valign=Gtk.Align.CENTER, accessible_role=Gtk.AccessibleRole.PRESENTATION)
    try:
        imagem.set_from_paintable(Gdk.Texture.new_from_bytes(GLib.Bytes.new(svg.encode())))
    except GLib.Error:
        pass   # sem leitor de SVG a janela fica sem ícones, mas o texto diz tudo
    return imagem


def icone(nome, tamanho=20, cor="#B4AFA6"):
    return _imagem(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" width="72" height="72" fill="none" stroke="{cor}" '
                   f'stroke-width="2" stroke-linecap="round" stroke-linejoin="round">{TRACOS[nome]}</svg>', tamanho)


def do_tom(tom, tamanho=20):
    return icone("neutro" if tom == "ausente" else tom, tamanho, CORES[tom])


def marca(tamanho=36):
    return _imagem(MARCA, tamanho)


def grafico(pontos, limite, fim, rotulos):
    """Temperatura da CPU desde o início, com o limite dela. rotulos: (do limite, do começo, do fim)."""
    largura, altura, esquerda, direita, topo, base = 760, 200, 48, 752, 14, 172
    temperaturas = [t for _, t in pontos] + ([limite] if limite else [])
    menor = min(30, min(temperaturas) // 10 * 10)
    maior = max(temperaturas) // 10 * 10 + 10
    fim = max(fim, pontos[-1][0], 1)

    def y(t):
        return base - (t - menor) / (maior - menor) * (base - topo)
    curva = " ".join(f"{esquerda + s / fim * (direita - esquerda):.1f},{y(t):.1f}" for s, t in pontos)
    letra = 'font-family="Manrope, DejaVu Sans, sans-serif" font-size="13" stroke="none"'
    partes = []
    passo = 20 if maior - menor > 50 else 10
    for t in range(int(menor), int(maior) + 1, passo):
        partes.append(f'<path d="M{esquerda} {y(t):.1f} H{direita}" stroke="#3A3D46"/>'
                      f'<text x="{esquerda - 8}" y="{y(t) + 4:.1f}" text-anchor="end" fill="#B4AFA6" {letra}>{t}°</text>')
    if limite:
        partes.append(f'<path d="M{esquerda} {y(limite):.1f} H{direita}" stroke="#F28B82" stroke-width="1.5" stroke-dasharray="6 5"/>'
                      f'<text x="{direita}" y="{y(limite) + 16:.1f}" text-anchor="end" fill="#F28B82" {letra}>{escape(rotulos[0])}</text>')
    partes.append(f'<polyline points="{curva}" stroke="#FFB020" stroke-width="2.5" stroke-linejoin="round" stroke-linecap="round"/>')
    partes.append(f'<text x="{esquerda}" y="{altura - 8}" fill="#B4AFA6" {letra}>{escape(rotulos[1])}</text>'
                  f'<text x="{direita}" y="{altura - 8}" text-anchor="end" fill="#B4AFA6" {letra}>{escape(rotulos[2])}</text>')
    svg = (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {largura} {altura}" width="{largura}" height="{altura}" fill="none">'
           f'{"".join(partes)}</svg>')
    try:
        textura = Gdk.Texture.new_from_bytes(GLib.Bytes.new(svg.encode()))
    except GLib.Error:
        return None   # sem leitor de SVG ficam os números
    return Gtk.Picture(paintable=textura, can_shrink=True, height_request=180, halign=Gtk.Align.START,
                       accessible_role=Gtk.AccessibleRole.PRESENTATION)
