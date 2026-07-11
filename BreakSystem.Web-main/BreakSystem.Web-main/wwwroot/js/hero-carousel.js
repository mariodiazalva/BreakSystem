(function () {
  var root = document.querySelector(".landing-hero__slides");
  if (!root) return;

  var slides = root.querySelectorAll(".landing-hero__slide");
  if (slides.length < 2) return;

  if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
    return;
  }

  var i = 0;
  var ms = 5000;

  window.setInterval(function () {
    slides[i].classList.remove("is-active");
    i = (i + 1) % slides.length;
    slides[i].classList.add("is-active");
  }, ms);
})();
