# Sourced by build.sh and package.sh: defaults BUILD_ARCH to this machine.
if [ -z "${BUILD_ARCH:-}" ]; then
	case "$(uname -s)" in
		Darwin*) BUILD_ARCH="osx" ;;
		*) BUILD_ARCH="linux" ;;
	esac
	case "$(uname -m)" in
		arm64|aarch64) BUILD_ARCH="$BUILD_ARCH-arm64" ;;
		*) BUILD_ARCH="$BUILD_ARCH-x64" ;;
	esac
fi
