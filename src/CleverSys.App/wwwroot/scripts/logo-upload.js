window.cleverImageTools = (() => {
    const measure = (dataUrl) => new Promise((resolve) => {
        const img = new Image();
        img.onload = () => {
            try {
                const canvas = document.createElement('canvas');
                canvas.width = img.naturalWidth;
                canvas.height = img.naturalHeight;
                const ctx = canvas.getContext('2d', { willReadFrequently: true });
                ctx.drawImage(img, 0, 0);
                let alpha = false;
                try {
                    const data = ctx.getImageData(0, 0, canvas.width, canvas.height).data;
                    for (let i = 3; i < data.length; i += 4) {
                        if (data[i] < 255) { alpha = true; break; }
                    }
                } catch { /* cross-origin/canvas taint — treat as opaque */ }
                resolve({ width: img.naturalWidth, height: img.naturalHeight, hasAlpha: alpha });
            } catch {
                resolve({ width: 0, height: 0, hasAlpha: false });
            }
        };
        img.onerror = () => resolve({ width: 0, height: 0, hasAlpha: false });
        img.src = dataUrl;
    });

    return { measure };
})();