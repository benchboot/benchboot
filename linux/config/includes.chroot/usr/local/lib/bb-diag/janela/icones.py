"""Ícones de traço da marca, com a cor já aplicada: o GTK não recolore ícone feito só de traços."""
from gi.repository import Gdk, GLib, Gtk

TRACOS = {
    "inicio": '<path d="M4 11 L12 4 L20 11 V20 H4 Z"/>',
    "discos": '<rect x="4" y="4" width="16" height="16" rx="2"/><circle cx="12" cy="11" r="4"/><path d="M8 17 h8"/>',
    "bateria": '<rect x="3" y="7" width="16" height="10" rx="2"/><path d="M22 11 v2 M7 10 v4 M11 10 v4"/>',
    "video": '<rect x="3" y="4" width="18" height="12" rx="2"/><path d="M8 20 h8 M12 16 v4"/>',
    "cpu": '<rect x="7" y="7" width="10" height="10" rx="1"/><path d="M10 3 v4 M14 3 v4 M10 17 v4 M14 17 v4 M3 10 h4 M3 14 h4 M17 10 h4 M17 14 h4"/>',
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
