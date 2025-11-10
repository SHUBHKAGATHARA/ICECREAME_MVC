// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Common JavaScript functions for the Ice Cream Store application

// Initialize all animations and effects when the DOM is fully loaded
document.addEventListener('DOMContentLoaded', function() {
    // Initialize testimonial carousel first (high priority)
    setTimeout(() => {
        initTestimonialCarousel();
    }, 100);
    
    // Initialize scroll animations
    setTimeout(() => {
        initScrollAnimations();
    }, 200);
    
    // Initialize parallax effects
    setTimeout(() => {
        initParallaxEffects();
    }, 300);
    
    // Initialize counter animations
    setTimeout(() => {
        initCounterAnimations();
    }, 400);
    
    // Initialize hover effects
    initHoverEffects();
    
    // Initialize lazy loading for images
    initLazyLoading();
    
    // Initialize smooth scrolling for anchor links
    initSmoothScrolling();
    
    // Force refresh animations for specific sections that might not load properly
    setTimeout(() => {
        const sections = [
            '.testimonials',
            '.featured-products',
            '.premium-collections'
        ];
        
        sections.forEach(selector => {
            const section = document.querySelector(selector);
            if (section) {
                section.classList.add('animated');
                const animatedChildren = section.querySelectorAll('.scale-in, .fade-in-section');
                animatedChildren.forEach(child => {
                    child.classList.add('animated');
                });
            }
        });
    }, 800);
});


/**
 * Debounce function to limit how often a function can be called
 * @param {Function} func - The function to debounce
 * @param {number} wait - The time to wait in milliseconds
 * @returns {Function} - The debounced function
 */
function debounce(func, wait) {
    let timeout;
    return function(...args) {
        const context = this;
        clearTimeout(timeout);
        timeout = setTimeout(() => func.apply(context, args), wait);
    };
}

/**
 * Throttle function to limit execution rate
 * @param {Function} func - The function to throttle
 * @param {number} limit - The time limit in milliseconds
 * @returns {Function} - The throttled function
 */
function throttle(func, limit) {
    let inThrottle;
    return function(...args) {
        const context = this;
        if (!inThrottle) {
            func.apply(context, args);
            inThrottle = true;
            setTimeout(() => inThrottle = false, limit);
        }
    };
}

/**
 * Initialize lazy loading for images with fade-in effect
 * @param {string} selector - CSS selector for lazy load images
 */
function initLazyLoading(selector = '.lazy-image') {
    const lazyImages = document.querySelectorAll(selector);
    
    if ('IntersectionObserver' in window) {
        const imageObserver = new IntersectionObserver((entries, observer) => {
            entries.forEach(entry => {
                if (entry.isIntersecting) {
                    const img = entry.target;
                    // Create a new image to preload
                    const tempImg = new Image();
                    tempImg.src = img.dataset.src;
                    
                    // When the image is loaded, apply it with a fade effect
                    tempImg.onload = () => {
                        img.src = img.dataset.src;
                        img.style.opacity = 0;
                        img.style.transition = 'opacity 0.5s ease';
                        setTimeout(() => {
                            img.style.opacity = 1;
                        }, 50);
                        img.classList.remove('lazy-image');
                    };
                    
                    imageObserver.unobserve(img);
                }
            });
        }, {
            rootMargin: '50px 0px',
            threshold: 0.1
        });
        
        lazyImages.forEach(img => {
            // Set initial state
            img.style.opacity = 0;
            imageObserver.observe(img);
        });
    } else {
        // Fallback for browsers that don't support IntersectionObserver
        lazyImages.forEach(img => {
            img.src = img.dataset.src;
            img.classList.remove('lazy-image');
        });
    }
}

/**
 * Show a loading overlay with animation
 * @param {boolean} show - Whether to show or hide the overlay
 * @param {string} selector - CSS selector for the loading overlay
 */
function toggleLoadingOverlay(show, selector = '#loading-overlay') {
    const overlay = document.querySelector(selector);
    if (overlay) {
        if (show) {
            // Prepare the overlay
            overlay.style.display = 'flex';
            document.body.classList.add('loading');
            overlay.classList.remove('d-none');

            // Trigger animation
            setTimeout(() => {
                overlay.style.opacity = '1';
                
                // Add spinner animation if it doesn't exist
                if (!overlay.querySelector('.spinner')) {
                    const spinner = document.createElement('div');
                    spinner.className = 'spinner';
                    spinner.innerHTML = '<div></div><div></div><div></div><div></div>';
                    overlay.appendChild(spinner);
                }
            }, 10);
        } else {
            // Hide with animation
            overlay.style.opacity = '0';
            document.body.classList.remove('loading');
            
            setTimeout(() => {
                overlay.classList.add('d-none');
            }, 300);
        }
    }
}

/**
 * Handle AJAX errors and display them to the user with toast notifications
 * @param {Error} error - The error object
 * @param {string} containerId - The ID of the container to show the error in
 * @param {string} message - Optional custom error message
 */
function handleAjaxError(error, containerId, message = null) {
    console.error('AJAX Error:', error);
    const container = document.getElementById(containerId);
    const errorMessage = message || 'An error occurred. Please try again later.';
    
    if (container) {
        container.innerHTML = `<div class="alert alert-danger">
            <i class="fas fa-exclamation-circle me-2"></i>
            ${errorMessage}
        </div>`;
    }
    
    // Show toast notification if bootstrap is available
    if (typeof bootstrap !== 'undefined' && bootstrap.Toast) {
        showToast('Error', errorMessage, 'error');
    }
}

/**
 * Display a toast notification
 * @param {string} title - Toast title
 * @param {string} message - Toast message
 * @param {string} type - Toast type (info, success, warning, error)
 */
function showToast(title, message, type = 'info') {
    // Create toast container if it doesn't exist
    let toastContainer = document.querySelector('.toast-container');
    if (!toastContainer) {
        toastContainer = document.createElement('div');
        toastContainer.className = 'toast-container position-fixed top-0 end-0 p-3';
        document.body.appendChild(toastContainer);
    }
    
    // Create toast element
    const toastEl = document.createElement('div');
    toastEl.className = `toast ${type}`;
    toastEl.setAttribute('role', 'alert');
    toastEl.setAttribute('aria-live', 'assertive');
    toastEl.setAttribute('aria-atomic', 'true');
    
    // Set toast content
    toastEl.innerHTML = `
        <div class="toast-header">
            <strong class="me-auto">${title}</strong>
            <button type="button" class="btn-close" data-bs-dismiss="toast" aria-label="Close"></button>
        </div>
        <div class="toast-body">${message}</div>
    `;
    
    // Add to container
    toastContainer.appendChild(toastEl);
    
    // Initialize and show toast
    const toast = new bootstrap.Toast(toastEl, {
        autohide: true,
        delay: 5000
    });
    toast.show();
    
    // Remove from DOM after hiding
    toastEl.addEventListener('hidden.bs.toast', () => {
        toastEl.remove();
    });
}

/**
 * Smooth scroll to element
 * @param {string} elementId - ID of the element to scroll to
 * @param {number} offset - Offset from the top in pixels
 */
function scrollToElement(elementId, offset = 80) {
    const element = document.getElementById(elementId);
    if (!element) return;
    
    const elementPosition = element.getBoundingClientRect().top;
    const offsetPosition = elementPosition + window.pageYOffset - offset;
    
    window.scrollTo({
        top: offsetPosition,
        behavior: 'smooth'
    });
}

// Initialize when the DOM is loaded
document.addEventListener('DOMContentLoaded', function() {
    // Initialize lazy loading
    initLazyLoading();
    
    // Initialize tooltips if bootstrap is available
    if (typeof bootstrap !== 'undefined' && bootstrap.Tooltip) {
        const tooltipTriggerList = [].slice.call(document.querySelectorAll('[data-bs-toggle="tooltip"]'));
        tooltipTriggerList.map(function (tooltipTriggerEl) {
            return new bootstrap.Tooltip(tooltipTriggerEl, {
                boundary: document.body
            });
        });
    }
    
    // Add smooth scrolling to all anchor links
    document.querySelectorAll('a[href^="#"]:not([href="#"])').forEach(anchor => {
        anchor.addEventListener('click', function(e) {
            e.preventDefault();
            const targetId = this.getAttribute('href').substring(1);
            scrollToElement(targetId);
        });
    });
});

/**
 * Initialize scroll animations for elements
 */
function initScrollAnimations() {
    const animatedElements = document.querySelectorAll('.fade-in-section, .fade-in-up, .fade-in-left, .fade-in-right, .scale-in');
    
    if ('IntersectionObserver' in window) {
        const elementObserver = new IntersectionObserver((entries, observer) => {
            entries.forEach(entry => {
                if (entry.isIntersecting) {
                    const element = entry.target;
                    element.classList.add('animated');
                    observer.unobserve(element);
                }
            });
        }, {
            rootMargin: '0px',
            threshold: 0.1
        });
        
        animatedElements.forEach(element => {
            elementObserver.observe(element);
        });
    } else {
        // Fallback for browsers that don't support IntersectionObserver
        animatedElements.forEach(element => {
            element.classList.add('animated');
        });
    }
    
    // Specifically handle featured products section with staggered animations
    const featuredSection = document.querySelector('.featured-products');
    if (featuredSection) {
        setTimeout(() => {
            featuredSection.classList.add('animated');
            const productCards = featuredSection.querySelectorAll('.product-card');
            productCards.forEach((card, index) => {
                setTimeout(() => {
                    card.classList.add('animated');
                }, 150 * index);
            });
        }, 300);
    }
    
    // Handle premium collections section with staggered animations
    const premiumSection = document.querySelector('.premium-collections');
    if (premiumSection) {
        setTimeout(() => {
            premiumSection.classList.add('animated');
            const collectionCards = premiumSection.querySelectorAll('.premium-collection-card');
            collectionCards.forEach((card, index) => {
                setTimeout(() => {
                    card.classList.add('animated');
                }, 150 * index);
            });
        }, 500);
    }
}

/**
 * Initialize parallax effects for background elements
 */
function initParallaxEffects() {
    const parallaxElements = document.querySelectorAll('.parallax-container');
    
    function updateParallax() {
        parallaxElements.forEach(element => {
            const scrollPosition = window.pageYOffset;
            const elementTop = element.offsetTop;
            const elementHeight = element.offsetHeight;
            const viewportHeight = window.innerHeight;
            
            // Check if element is in viewport
            if (scrollPosition + viewportHeight > elementTop && 
                scrollPosition < elementTop + elementHeight) {
                const distance = scrollPosition - elementTop;
                const speed = element.dataset.speed || 0.5;
                element.style.backgroundPositionY = `${distance * speed}px`;
            }
        });
    }
    
    // Add scroll event listener with throttle
    window.addEventListener('scroll', throttle(updateParallax, 10));
    
    // Initial update
    updateParallax();
}

/**
 * Initialize counter animations for statistics
 */
function initCounterAnimations() {
    const counters = document.querySelectorAll('.counter-value');
    
    if ('IntersectionObserver' in window) {
        const counterObserver = new IntersectionObserver((entries, observer) => {
            entries.forEach(entry => {
                if (entry.isIntersecting) {
                    const counter = entry.target;
                    const target = parseInt(counter.dataset.target, 10);
                    const duration = parseInt(counter.dataset.duration, 10) || 2000;
                    let start = 0;
                    const increment = Math.ceil(target / (duration / 16));
                    
                    const updateCounter = () => {
                        start += increment;
                        if (start < target) {
                            counter.textContent = start;
                            requestAnimationFrame(updateCounter);
                        } else {
                            counter.textContent = target;
                        }
                    };
                    
                    updateCounter();
                    observer.unobserve(counter);
                }
            });
        }, {
            threshold: 0.5
        });
        
        counters.forEach(counter => {
            counterObserver.observe(counter);
        });
    }
}

/**
 * Initialize testimonial carousel with auto-rotation
 */
function initTestimonialCarousel() {
    const testimonialTrack = document.querySelector('.testimonial-track');
    if (!testimonialTrack) return;
    
    const slides = testimonialTrack.querySelectorAll('.testimonial-slide');
    const prevButton = document.querySelector('.testimonial-prev');
    const nextButton = document.querySelector('.testimonial-next');
    const indicators = document.querySelector('.testimonial-indicators');
    let currentIndex = 0;
    let autoRotateInterval;
    
    // Create indicators
    if (indicators) {
        slides.forEach((_, index) => {
            const indicator = document.createElement('button');
            indicator.setAttribute('aria-label', `Go to testimonial ${index + 1}`);
            indicator.classList.add('testimonial-indicator');
            if (index === 0) indicator.classList.add('active');
            
            indicator.addEventListener('click', () => {
                currentIndex = index;
                showSlide(currentIndex);
                resetAutoRotate();
            });
            
            indicators.appendChild(indicator);
        });
    }
    
    function showSlide(index) {
        // Remove active class from all slides and indicators
        slides.forEach(slide => {
            slide.classList.remove('active');
            slide.style.display = 'none';
        });
        
        if (indicators) {
            const indicatorButtons = indicators.querySelectorAll('.testimonial-indicator');
            indicatorButtons.forEach(btn => btn.classList.remove('active'));
            if (indicatorButtons[index]) indicatorButtons[index].classList.add('active');
        }
        
        // Add active class to current slide
        slides[index].classList.add('active');
        slides[index].style.display = 'block';
        
        // Ensure the scale-in animation is applied
        const card = slides[index].querySelector('.testimonial-card');
        if (card) {
            card.classList.remove('animated');
            setTimeout(() => {
                card.classList.add('animated');
            }, 10);
        }
    }
    
    function nextSlide() {
        currentIndex = (currentIndex + 1) % slides.length;
        showSlide(currentIndex);
    }
    
    function prevSlide() {
        currentIndex = (currentIndex - 1 + slides.length) % slides.length;
        showSlide(currentIndex);
    }
    
    function resetAutoRotate() {
        clearInterval(autoRotateInterval);
        autoRotateInterval = setInterval(nextSlide, 5000);
    }
    
    // Set initial state
    showSlide(currentIndex);
    
    // Auto-rotate slides every 5 seconds
    resetAutoRotate();
    
    // Add click event listeners for manual navigation
    if (prevButton) {
        prevButton.addEventListener('click', () => {
            prevSlide();
            resetAutoRotate();
        });
    }
    
    if (nextButton) {
        nextButton.addEventListener('click', () => {
            nextSlide();
            resetAutoRotate();
        });
    }
}

/**
 * Initialize hover effects for interactive elements
 */
function initHoverEffects() {
    // Add hover effects to feature cards
    const featureCards = document.querySelectorAll('.feature-card');
    featureCards.forEach(card => {
        card.addEventListener('mouseenter', () => {
            card.classList.add('hover');
        });
        
        card.addEventListener('mouseleave', () => {
            card.classList.remove('hover');
        });
    });
    
    // Add hover effects to buttons
    const buttons = document.querySelectorAll('.btn-custom');
    buttons.forEach(button => {
        button.addEventListener('mouseenter', () => {
            button.classList.add('pulse');
        });
        
        button.addEventListener('mouseleave', () => {
            button.classList.remove('pulse');
        });
    });
}

/**
 * Initialize smooth scrolling for anchor links
 */
function initSmoothScrolling() {
    const anchorLinks = document.querySelectorAll('a[href^="#"]:not([href="#"])');
    
    anchorLinks.forEach(link => {
        link.addEventListener('click', function(e) {
            e.preventDefault();
            
            const targetId = this.getAttribute('href');
            const targetElement = document.querySelector(targetId);
            
            if (targetElement) {
                const headerOffset = 80; // Adjust based on your fixed header height
                const elementPosition = targetElement.getBoundingClientRect().top;
                const offsetPosition = elementPosition + window.pageYOffset - headerOffset;
                
                window.scrollTo({
                    top: offsetPosition,
                    behavior: 'smooth'
                });
            }
        });
    });
}
