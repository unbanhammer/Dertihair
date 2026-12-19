# Local package: run `makepkg -si` in this folder.
pkgname=dertihair
pkgver=1.0.0
pkgrel=4
pkgdesc='Crosshair overlay for X11 and Wayland'
arch=('x86_64')
url='https://github.com/unbanhammer/Dertihair'
license=('custom')
depends=('qt6-base' 'qt6-wayland' 'layer-shell-qt' 'libxcb')
makedepends=('cmake')

build() {
  cmake -S "$startdir" -B "$srcdir/build" -DCMAKE_BUILD_TYPE=None -DCMAKE_INSTALL_PREFIX=/usr
  cmake --build "$srcdir/build"
}

package() {
  DESTDIR="$pkgdir" cmake --install "$srcdir/build"
}
